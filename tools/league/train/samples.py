"""读样本文件（格式 solostone-samples/5，写它的是 sim/league/Samples.cs），整理成数组；路线标签也在这里算。

文件是小端的。开头：8 个字节 "LSAMPLE5"，每行几个数（int），卡表词表（int 张数，每张一个 .NET BinaryWriter 的串：
7 位编码的长度加 UTF-8），原型词表（int 个数；每个是名字串、职业串、占比万分比 int、卡组画像 52 个 short），
这一个文件的说明（串）。
然后一局接一局：序号、状态（最低位表示完成，高位是逐局质量标志）、赢家、回合数、记下的决定数、我的原型序号、对方的原型序号、我的牌表的画像
（52 个 short）、8 个每局统计——以上和格式 3 一样；然后是新加的：种子（int）、先手（int，1 或 2）、我的牌表号（串）、
对方的牌表号（串）、终局痕迹（int 对数，每对是卡牌序号 int 加张数 int，按卡牌序号升序，没有是 0 对）、决定数，
再是一个决定接一个决定：84 个字节的头（格式 4 的 52 字节：一局里第几个决定、谁的、第几回合、种类（0 换牌，1 普通）、
答案、阶段、策略当时报的胜率（单精度）、手牌、我的随从、对方的随从、计数、动作各几行、这个决定往后模拟了几局（没标是 0）；
再加格式 5 的质量块 8 个 int：q_flags 旗标（DecisionQualityFlags 的位序，见 Q_FLAGS）、q_attempts 尝试数、q_completed 回传数、
q_refused 拒答槽数、q_voided 作废槽数、q_fault 内部故障槽数、q_dead 死路加截断的槽数、q_unindexed 根观察里词表外的行数——
守恒 q_attempts == q_completed + q_refused + q_dead + q_voided；换牌、老师座位、重演转换全 0），
然后是这个决定的状态行块：行数 int，行是 44 个字节（卡牌序号 int、第二张卡 int、
原型序号 int、16 个 short），一行的四段在这个决定里按列排——先全部行的卡、全部行的第二卡、全部行的原型、全部的数；
再是动作块：动作数 int，行是 40 个字节（卡牌序号 int、第二张卡 int、16 个 short——动作行没有原型列），
排法和状态行一样按列排（换牌的决定动作数是 0）。尾巴的次序固定：答案是访问次数（-2）的决定先有访问次数段
（int 的个数把整段数完，个数之后先是那几个访问数；写侧开了逐动作均值 SOLOSTONE_RECORD_Q、说明串带 record-q=1
时，访问数后面跟哨兵 -1 和每个动作一个 float32 搜索均值，个数 = 2×动作数 + 1，读侧照个数与哨兵认段、把访问数
裁回动作数那么多——访问数非负，-1 不可能是访问数；没开时个数正好是动作数，字节与旧文件逐位相同），往后模拟了
几局的决定再有四个 int：终结的局数、威胁的局数、崩了的局数、没打完的局数
（「都不是」= 往后模拟的减这四个）；没标的决定两个尾巴都没有。头和块是一个决定一个决定挨着的，不是先写完
所有的头。状态行里没有动作行：动作单独成张量（种类 11 只在网络那边当动作行的行种类用）。
最后一局之后是文件尾：int -1，然后 7 个 int（没打完的局数、采集时抛了的局数、局数、决定数、往后模拟的局数、
其中崩了的、其中没打完的）加两个 long（打这些局的墙钟毫秒、往后模拟的墙钟毫秒）。文件在文件尾的最后一个字节
结束；没有文件尾的文件是被截断的，读侧报错。

状态行的固定 18 行（Observation.FixedRows）：第 0 行全局（种类 0），第 1、2 行我的资源、对方的资源（种类 14、15），
第 3 到 8 行两边的英雄、技能、武器（种类 1 到 6），第 9 行我的卡组（种类 16），第 10 到 17 行候选卡组
（种类 12，8 行）；后面是手牌（7）、我的随从（8）、对方的随从（9）、激活计数（13）、计数（10）。KINDS 17（0 到 16）。

答案：普通决定是合法清单里的下标（动作块里的第几个动作），没有答案是 -1；换牌是手牌各行的「留」压成的位；
访问次数是 -2 加那串数。

作废规则（12-16 设计第 3 节）：一个决定往后模拟的局数里，崩了的和没打完的合起来超过一半，它的两个往后模拟
标签作废（label_valid）。有效标签的终结率和威胁率都以打完的局数为分母。

内存：第 0 轮的采集是 12 份文件、4.8 GB，拆成列是 4.1 GB；带 CUDA 的那台机器空闲内存只有 4.8 GB，整份解码进内存放不下。
所以 load 走磁盘缓存（cache_root：仓库的 private/train-run/cache/samples-5-v<版本>/<digest>/）。第一次见到一份文件清单时流式地建：
一次只解码一份文件，把它的块写进缓存文件就放掉，内存里任何时刻只有一份文件解码出来的列；以后同一份清单直接内存映射
缓存里的行表，不解码。状态行是 int16 [行, 19] 的一张表（卡、第二卡、原型、16 个数各一列），动作行是 [行, 18] 的另一张：
一个决定的状态行在文件里是连着的一块，按页读进来时一个决定只碰一两页（每列一个文件要碰七处，第 0 轮那样放不进内存的
集合每 epoch 就要多读几倍）。Samples 的 card、card2、deck、num、acard、acard2、anum 是这两张表的列视图，别的代码照旧按列用。
每个决定、每局的小数组加载时读进内存（第 0 轮不到两百兆）；访问次数（visits）和逐动作搜索均值（means，写侧开了
SOLOSTONE_RECORD_Q 才有）是变长的，各存一份（int32 / float32）加偏移，取的时候才解（Ragged）。缓存目录是
samples-5-v<版本>/<清单的身份>-<内容的摘要>/：路径、座位筛选、缓存的版本定身份，文件的大小和修改
时间定内容；内容换了就是另一个目录，旧的扫掉（还有进程映射着、删不掉的留给下一次见到这份清单的时候）；另一个目录下的
硬链接是另一份缓存。建不了缓存（建不了目录、写不了）就退回整份解码进内存（decode）。
Samples.release() 把行表的页从进程的工作集里放出去（训练时每隔一段批调一次）。SOLOSTONE_SAMPLE_CACHE 环境变量把缓存
挪到别处（off 关掉）。

路线标签（12-16 设计第 4 节，Routes）：只用赢了的、打完了的局；按我的牌表分开，各自聚成固定类数的若干类，特征是
终局痕迹（这个座位打出的牌各有几张——Samples.cs 的 Trace 读的是 PlayHistory，只在打出时记一条）和回合数。
类数是模型常数（model.ROUTE_CLASSES），聚类中心随模型存盘（检查点和 ONNX 的元数据）。同一副牌表的类号含义相同，
不同牌表的不同：输出层是同一个，网络从行里认出这是哪副牌。赢了的局不够多的牌表不聚，它的局不训练这一头。
"""
from __future__ import annotations

import hashlib
import json
import mmap
import os
import shutil
import struct
import sys
import time
from dataclasses import dataclass
from pathlib import Path

import numpy as np

from .readback import game_status

MAGIC = b"LSAMPLE5"
SAMPLE_FORMAT = "solostone-samples/5"   # 冻结清单记的版本串（corpus.inspect 的 sample_format）
FIXED_ROWS = 18            # Observation.FixedRows：全局 1 + 两边英雄技能武器 6 + 资源 2 + 候选 8 + 我的卡组 1
WIDTH = 16
STATS = 8
KINDS = 17                 # 行种类 0 到 16
PROFILE_LEN = 52           # Observation.ProfileLen：画像 49 个数，尾部留 3 个 0
MAX_ROWS = 171             # Observation.MaxRows：状态行上限（FixedRows + 手 10 + 场面 14 + 激活 1 + 计数 128）
MAX_ACTIONS = 512          # Observation.MaxActions：动作张量上限（只截断并计数，是诊断不是门）
ACTIVATION_ROWS = 1        # Observation.ActivationRows
CANDIDATE_START = 10       # 固定块里候选 8 行从第几行起（第 0 行全局、1–2 资源、3–8 英雄技能武器、9 我的卡组之后）
OWN_DECK_ROW = 9           # 我的卡组行（种类 16）：固定块的第 9 行
CANDIDATE_KIND = 12        # Observation.KindCandidate
ACTIVATION_KIND = 13       # Observation.KindActivation
MY_RESOURCE_KIND = 14      # Observation.KindMyResource
THEIR_RESOURCE_KIND = 15   # Observation.KindTheirResource
OWN_DECK_KIND = 16         # Observation.KindOwnDeck
ROUTE_MIN_SHARE = 0.05     # 路线只读在这副牌表赢了的局里至少这么多比例的局里打出过的卡
ROUTE_MIN_GAMES = 100      # 赢了的训练局不到这个数的牌表不聚类：它的局不训练路线头，报告里也不出它的路线
ROUTE_SPREAD_UP_TO = 12    # 选类数用的组内离散曲线量到几类

# 每个决定开头的 21 个数（行数不在里面；actions 是动作块的行数，rollouts 是这个决定往后模拟的局数；
# 末尾 8 个是格式 5 的质量块：旗标和搜索尝试数按出口的分账，守恒 attempts == completed + refused + dead + voided）
HEAD = np.dtype([("step", "<i4"), ("seat", "<i4"), ("turn", "<i4"), ("kind", "<i4"), ("label", "<i4"), ("phase", "<i4"),
                 ("value", "<f4"), ("hand", "<i4"), ("mine", "<i4"), ("theirs", "<i4"), ("counts", "<i4"), ("actions", "<i4"),
                 ("rollouts", "<i4"), ("q_flags", "<u4"), ("q_attempts", "<i4"), ("q_completed", "<i4"), ("q_refused", "<i4"),
                 ("q_voided", "<i4"), ("q_fault", "<i4"), ("q_dead", "<i4"), ("q_unindexed", "<i4")])
HEAD_BYTES = HEAD.itemsize                  # 84
# 决定头 q_flags 的位（Samples.cs 的 DecisionQualityFlags，位序是文件格式的一部分）
Q_VOCAB_MISSING, Q_UNSEEN_ROOT, Q_REFUSED_LEAF, Q_DEAD_END, Q_TRUNCATED, Q_ILLEGAL, Q_FALLBACK, Q_OVERFLOW = (
    1, 2, 4, 8, 16, 32, 64, 128)
Q_GUARDED, Q_KEEP_ALL, Q_UNIFORM_PRIOR = 256, 512, 1024
# 这几位置上的决定没有搜索的判断：四类拒答（词表外、没见过、拒答叶、非法值）、填充（死路、截断）和退回
Q_NO_ANSWER = Q_VOCAB_MISSING | Q_UNSEEN_ROOT | Q_REFUSED_LEAF | Q_DEAD_END | Q_TRUNCATED | Q_ILLEGAL | Q_FALLBACK
Q_BITS = {"vocab_missing": Q_VOCAB_MISSING, "unseen_root": Q_UNSEEN_ROOT, "refused_leaf": Q_REFUSED_LEAF, "dead_end": Q_DEAD_END,
          "truncated": Q_TRUNCATED, "illegal": Q_ILLEGAL, "fallback": Q_FALLBACK, "overflow": Q_OVERFLOW, "guarded": Q_GUARDED,
          "keep_all": Q_KEEP_ALL, "uniform_prior": Q_UNIFORM_PRIOR}
STATE_ROW_BYTES = 12 + 2 * WIDTH            # 一行状态行在文件里占的字节：卡牌序号、第二张卡、原型序号各 4 个，数 16 个各 2 个
ACTION_ROW_BYTES = 8 + 2 * WIDTH            # 一行动作行：卡牌序号、第二张卡各 4 个（没有原型列），数 16 个各 2 个
# 文件尾：int -1 之后是 7 个 int 加两个 long，名字按次序
TRAILER_FIELDS = ("games_unfinished", "games_crashed", "games", "decisions", "rollouts", "rollout_crashed",
                  "rollout_unfinished", "game_ms", "label_ms")
TRAILER_BYTES = 7 * 4 + 2 * 8               # 44
# 固定 18 行各自的种类，照 Observation.Kind：0 全局，1、2 资源，3 到 8 英雄技能武器，9 我的卡组，10 到 17 候选
FIXED_KINDS = (0, MY_RESOURCE_KIND, THEIR_RESOURCE_KIND, 1, 2, 3, 4, 5, 6, OWN_DECK_KIND,
               CANDIDATE_KIND, CANDIDATE_KIND, CANDIDATE_KIND, CANDIDATE_KIND,
               CANDIDATE_KIND, CANDIDATE_KIND, CANDIDATE_KIND, CANDIDATE_KIND)
# 每个决定一列的数组及其类型；每局一列的数组及其类型
DECISION_TYPES = dict(label="<i4", phase="<i1", kind="<i1", seat="<i1", turn="<i2", value="<f4", hand="<i2", mine="<i2",
                      theirs="<i2", counts="<i2", actions="<i2", roll_k="<i4", roll_finish="<i4", roll_threat="<i4",
                      roll_crash="<i4", roll_unfinished="<i4", game="<i4",
                      q_flags="<u4", q_attempts="<i4", q_completed="<i4", q_refused="<i4", q_voided="<i4", q_fault="<i4",
                      q_dead="<i4", q_unindexed="<i4")
GAME_TYPES = dict(winner="<i1", finished="<i1", turns="<i2", mine_arch="<i2", their_arch="<i2", seed="<i4", first="<i1",
                  source="<i2", quality="<u2")
ROW_COLUMNS = ("card", "card2", "deck")
ACTION_COLUMNS = ("acard", "acard2")
GAME_BOXES = ("my_deck", "their_deck", "trace")
KIND_CHUNK = 50_000        # row_kinds 每次算几个决定的行

# 磁盘缓存（load 走它，说明在文件开头）
CACHE_VERSION = 5                 # 缓存的格式：行表怎么排、哪个数组进哪个文件变了的加一，旧缓存自动作废
                                  # （决定头多了格式 5 的质量块 q_* 八列）
CACHE_HOME = Path(__file__).resolve().parents[3] / "private" / "train-run" / "cache"   # 仓库的 private/ 下，不入库
STATE_WIDTH = 3 + WIDTH           # 状态行表的一行：卡、第二卡、原型，加 16 个数（都是 int16）
ACTION_WIDTH = 2 + WIDTH          # 动作行表的一行：卡、第二卡，加 16 个数
BULK = ("state", "action", "visits", "ameans")   # 内存映射的数组文件；其余的加载时读进内存
STALE_BUILD_SECONDS = 3600    # 正在建的缓存目录（.building-<pid>）这么久还没改名：是崩了留下的，扫掉
VERBOSE = True                    # 建了还是用了缓存说一行（测试里关掉）


@dataclass
class Samples:
    """几份样本文件合在一起的数组。下标 D 是决定，R 是状态行，RA 是动作行，G 是局（一份文件里一个座位记的一局）。"""

    vocab: list
    tag: str
    card: np.ndarray     # int16 [R]：这一行的卡在词表里的序号，没有卡是 -1
    card2: np.ndarray    # int16 [R]：状态行的第二张卡
    deck: np.ndarray     # int16 [R]：这一行的原型在原型词表里的序号，候选行之外是 -1
    num: np.ndarray      # int16 [R, 16]
    start: np.ndarray    # int64 [D + 1]：每个决定的状态行从第几行开始
    acard: np.ndarray    # int16 [RA]：动作行做出动作的那张卡（词表序号，没有是 -1）
    acard2: np.ndarray   # int16 [RA]：动作行的第二张卡（目标、选项、泰坦的技能）
    anum: np.ndarray     # int16 [RA, 16]：动作行的 16 个数（第 0 格是动作种类，引擎编号加一）
    astart: np.ndarray   # int64 [D + 1]：每个决定的动作行从第几行开始；答案从这里数起
    hand: np.ndarray     # int16 [D]
    mine: np.ndarray
    theirs: np.ndarray
    counts: np.ndarray
    actions: np.ndarray  # int16 [D]：动作块的行数（和 astart 的差一致，读的时候核对过）
    label: np.ndarray    # int32 [D]：合法清单里的下标（-2 是访问次数），没有答案是 -1
    phase: np.ndarray    # int8 [D]：0 无、1 换牌、2 普通，3 起各来源自定义
    kind: np.ndarray     # int8 [D]：0 换牌，1 普通
    seat: np.ndarray     # int8 [D]
    turn: np.ndarray     # int16 [D]：game.Turn，对局计数器的第几回合（先手的第一个回合是 1）
    value: np.ndarray    # float32 [D]：策略当时报的胜率（搜索座位是搜索的根均值，见 search_value()）；没报（退回了）是 nan
    visits: np.ndarray | Ragged   # [D]：答案是访问次数时的那串数（int32 数组），其他答案 None；缓存来的是按需解出来的。
                                  # 写侧开了逐动作均值（SOLOSTONE_RECORD_Q）的 -2 决定，尾巴里的哨兵和均值已裁掉，长度照旧 = 动作数
    roll_k: np.ndarray   # int32 [D]：这个决定往后模拟了几局，没标是 0
    roll_finish: np.ndarray  # int32 [D]：往后模拟里终结的局数
    roll_threat: np.ndarray  # int32 [D]：往后模拟里威胁的局数
    roll_crash: np.ndarray  # int32 [D]：往后模拟里崩了的局数
    roll_unfinished: np.ndarray  # int32 [D]：往后模拟里没打完的局数；「都不是」= roll_k 减这四个
    game: np.ndarray     # int32 [D]：属于第几局
    source: np.ndarray   # int16 [G]：这一局来自第几份文件
    winner: np.ndarray   # int8 [G]
    finished: np.ndarray  # int8 [G]
    turns: np.ndarray    # int16 [G]
    mine_arch: np.ndarray  # int16 [G]：这个座位看的原型（我的）
    their_arch: np.ndarray  # int16 [G]：对方的
    mine_profile: np.ndarray  # int16 [G, 52]：这一局我的牌表的画像
    stats: np.ndarray    # int32 [G, 8]
    seed: np.ndarray     # int32 [G]：这一局的种子（同一局两个座位的两份记录是同一个种子）
    first: np.ndarray    # int8 [G]：先手是几号座位
    my_deck: np.ndarray  # object [G]：我的牌表号（统计文件的 deck_id，不知道是 ""）
    their_deck: np.ndarray  # object [G]：对方的牌表号
    trace: np.ndarray    # object [G]：终局痕迹，每局一个 (卡牌序号, 张数) 对的清单，按卡牌序号升序
    arch_names: list
    arch_classes: list
    arch_shares: list
    arch_profiles: np.ndarray  # int16 [A, 52]：原型词表每条的卡组画像
    run: list            # 每份文件一个文件尾：games_unfinished、games_crashed、games、decisions、rollouts、
                         # rollout_crashed、rollout_unfinished、game_ms、label_ms
    state_table: np.ndarray | None = None   # 缓存来的：状态行表 int16 [行, STATE_WIDTH]；card、card2、deck、num 是它的列视图
    action_table: np.ndarray | None = None  # 缓存来的：动作行表 int16 [行, ACTION_WIDTH]
    cache: str | None = None                # 从哪个缓存目录读出来的（直接解码进内存的是 None）
    quality: np.ndarray | None = None       # uint16 [G]：逐局质量标志，旧文件解码为 0
    means: np.ndarray | Ragged | None = None  # [D]：答案是访问次数且写侧开了逐动作均值（SOLOSTONE_RECORD_Q）的决策的
                                  # 逐动作搜索均值（float32 数组，动作块同序，没访问是 nan），其余决策 None；缓存来的是
                                  # 按需解出来的。search_action_values() 取它；手工构造的 Samples 不给就是没有（None）
    # 格式 5 的质量块（每决定一列；手工构造的 Samples 不给就是没有，refused() 那时按「都没有拒答」算）
    q_flags: np.ndarray | None = None       # uint32 [D]：Q_* 位的按位或（哪几类不计有效票的出口碰过这个决定）
    q_attempts: np.ndarray | None = None    # int32 [D]：搜索的尝试数（含拒答、死路、截断、作废）
    q_completed: np.ndarray | None = None   # int32 [D]：回传的槽数（= 原始访问数之和；Gumbel 下 visits 是改进策略计数，和不等）
    q_refused: np.ndarray | None = None     # int32 [D]：停在拒答叶的槽数（含全部可匹配的子都拒答的子树出口）
    q_voided: np.ndarray | None = None      # int32 [D]：作废的槽数（克隆、评估、世界、内部故障、非法值）
    q_fault: np.ndarray | None = None       # int32 [D]：内部故障的槽数
    q_dead: np.ndarray | None = None        # int32 [D]：死路加截断的槽数（不回传）
    q_unindexed: np.ndarray | None = None   # int32 [D]：根观察里词表外的行数

    def refused(self, idx=None) -> np.ndarray:
        """只读取指定批次的拒答标记，省略下标时返回全量。四类拒答（词表外、没见过、拒答叶、非法值）、填充（死路、截断）
        和退回，按 q_flags 判；没有质量块的 Samples（手工构造）一律 False。搜索的 value 和改进策略计数只在 refused() 为假
        的决定上是搜索的判断——batches 的目标断言和评估器的健康分账都拿它当门。"""
        if self.q_flags is None:
            return np.zeros(self.decisions if idx is None else len(idx), dtype=bool)
        flags = self.q_flags if idx is None else self.q_flags[idx]
        return (flags & Q_NO_ANSWER) != 0

    def effective_visits(self) -> np.ndarray:
        """visits（object [D]）只留没有拒答的决定：refused() 为真的决定给 None，其余照 visits。策略目标从它取，
        拒答过的决定不从它的改进策略计数学（计数里没有真值的候选本来就是 0）。"""
        out = np.empty(self.decisions, dtype=object)
        refused = self.refused()
        for i in range(self.decisions):
            out[i] = None if refused[i] else self.visits[i]
        return out

    def release(self) -> None:
        """缓存来的样本：把两张行表的页从进程的工作集里放出去（页还在系统缓存里，再碰到是软缺页）。训练时每隔一段批
        调一次，进程的内存就不随摸过的行数长。直接解码的是空操作。"""
        for table in (self.state_table, self.action_table):
            if table is not None:
                _release_pages(table)

    @property
    def decisions(self) -> int:
        return len(self.label)

    @property
    def rows(self) -> int:
        return len(self.card)

    @property
    def games(self) -> int:
        return len(self.winner)

    def lengths(self) -> np.ndarray:
        """每个决定有几行状态行。"""
        return np.diff(self.start)

    def action_lengths(self) -> np.ndarray:
        """每个决定有几个动作。"""
        return np.diff(self.astart)

    def row_kinds(self) -> np.ndarray:
        """每一状态行的种类（int8 [R]），由各段的行数推出来，和 Observation.Kind 一样。
        按决定分段算：内存里不同时放全表每行一份的几个大数组。"""
        out = np.empty(self.rows, dtype=np.int8)
        for lo in range(0, self.decisions, KIND_CHUNK):
            hi = min(lo + KIND_CHUNK, self.decisions)
            lengths = self.lengths()[lo:hi]
            position = np.arange(int(lengths.sum()), dtype=np.int32) - np.repeat((self.start[lo:hi] - self.start[lo]).astype(np.int32), lengths)
            blocks = tuple(np.repeat(block[lo:hi], lengths) for block in (self.hand, self.mine, self.theirs, self.counts))
            out[self.start[lo]:self.start[hi]] = row_kinds(position, *blocks)
        return out

    def outcome(self) -> np.ndarray:
        """每个决定的主角最后赢了没有：1 赢，0 输，打完了的平局 0.5（评估器设计第 6 节），没打完是 nan。"""
        won = self.winner[self.game] == self.seat
        lost = (self.winner[self.game] != 0) & ~won
        done = self.finished[self.game] == 1
        out = np.full(self.decisions, np.nan, dtype=np.float32)
        out[done & won] = 1.0
        out[done & lost] = 0.0
        out[done & (self.winner[self.game] == 0)] = 0.5
        return out

    def search_value(self) -> np.ndarray:
        """每个决策的搜索根值（float32 [D]，搜索方视角的胜率），没跑搜索的决定是 nan。文件里装它的是决策头的 value
        字段（RecordingPolicy 记 IValuePolicy.LastValue，MctsPolicy 上就是 Search.RootValue；SamplesProof 逐决定对拍），
        「这个决定跑过搜索」的凭据是答案是访问次数（label == -2）——只有搜索自博弈座位这么答。换牌、唯一合法动作、
        回退的决定 value 本来就是 nan；老师、重演转换、网络自己出手的记录 value 是别家语义，靠 -2 这一关挡在外面。
        拒答过的决定（refused()：四类拒答、填充、退回，格式 5 的质量块）也是 nan：它的根值是残缺树的均值，不当目标。
        危险软蒸馏的座内差分和树内值蒸馏只吃这一路。"""
        mask = (self.label == -2) & ~self.refused()
        out = np.full(self.decisions, np.nan, dtype=np.float32)
        out[mask] = self.value[mask]
        return out

    def search_action_values(self) -> np.ndarray | Ragged:
        """每个决策的逐动作搜索均值（object [D]）：答案是访问次数且写侧开了逐动作均值（SOLOSTONE_RECORD_Q）的决策
        是一个 float32 数组，和动作块同序同长，没访问过的动作是 nan；其余决策 None。缓存来的按需解出（Ragged），
        和 visits 同一个读法。文件里装它的是 -2 决定访问段后面的「哨兵 -1 + 每个动作一个 float」（SamplesProof
        对拍写侧的 MctsPolicy.LastMeanValues）；旧文件、没开门的文件里全是 None。「跑过搜索」的凭据与
        search_value() 同一关（label == -2）。有了它，回合重要性（动作间价值差）和「这张牌该不该出」
        （Q(出) - 这里的 V = search_value()）全部离线可得。"""
        if self.means is None:
            return np.full(self.decisions, None, dtype=object)
        return self.means

    def record_seat(self) -> np.ndarray:
        """每一份记录是几号座位记的（int8 [G]）：取它决定的座位（一份记录里的决定都是同一个座位的）。"""
        seat = np.zeros(self.games, dtype=np.int8)
        seat[self.game] = self.seat
        return seat

    def won(self) -> np.ndarray:
        """每一份记录的主角最后赢了没有（bool [G]）；没打完的不算。"""
        return (self.finished == 1) & (self.winner == self.record_seat())

    def rollout_completed(self) -> np.ndarray:
        """每个决定打完的前推局数，包含终结、威胁及其他结局。"""
        return self.roll_k - self.roll_crash - self.roll_unfinished

    def label_valid(self) -> np.ndarray:
        """往后模拟的两个标签能不能用来训练（12-16 设计第 3 节）：标过的决定里，崩了的和没打完的合起来不超过一半的才算。"""
        return (self.roll_k > 0) & ((self.roll_crash + self.roll_unfinished) * 2 <= self.roll_k)

    def route_keys(self) -> np.ndarray:
        """路线按什么分开（object [G]）：我的牌表号；不知道牌表号的原型名（"arch:" 加名字）；都不知道是空串。"""
        keys = np.array([key if key else "" for key in self.my_deck.tolist()], dtype=object)
        named = np.nonzero((keys == "") & (self.mine_arch >= 0) & (self.mine_arch < len(self.arch_names)))[0]
        for g in named:
            keys[g] = f"arch:{self.arch_names[self.mine_arch[g]]}"
        return keys


def row_kinds(position, hand, mine, theirs, counts) -> np.ndarray:
    """每一状态行的种类：position 是这一行在它的决定里排第几，其余是这个决定各段有几行。
    固定 18 行是 0 到 6（头部各行）、14、15（两行资源）、8 个 12（候选）、16（我的卡组），
    接着是手牌（7）、我的随从（8）、对方的随从（9）、激活计数（13）、计数（10）；状态行里没有动作行。"""
    after_hand = FIXED_ROWS + hand
    after_mine = after_hand + mine
    after_theirs = after_mine + theirs
    after_activation = after_theirs + ACTIVATION_ROWS
    after_counts = after_activation + counts
    return np.where(position < FIXED_ROWS, np.array(FIXED_KINDS, dtype=np.int8)[np.clip(position, 0, FIXED_ROWS - 1)],
                    np.where(position < after_hand, np.int8(7),
                             np.where(position < after_mine, np.int8(8),
                                      np.where(position < after_theirs, np.int8(9),
                                               np.where(position < after_activation, np.int8(ACTIVATION_KIND),
                                                        np.int8(10)))))).astype(np.int8)


def _string(data, at: int) -> tuple[bytes, int]:
    """.NET BinaryWriter 的串：7 位编码的长度，然后内容。"""
    length = 0
    shift = 0
    while True:
        byte = data[at]
        at += 1
        length |= (byte & 0x7F) << shift
        if not byte & 0x80:
            break
        shift += 7
    return bytes(data[at:at + length]), at + length


def _int32(data, at: int) -> tuple[int, int]:
    return struct.unpack_from("<i", data, at)[0], at + 4


def _trace(data, at: int, count: int) -> tuple[list, int]:
    """终局痕迹：count 对 (卡牌序号, 张数)。张数至少 1，卡牌序号严格升序。"""
    trace = []
    last = -1
    for _ in range(count):
        index, at = _int32(data, at)
        copies, at = _int32(data, at)
        if copies < 1:
            raise ValueError(f"the end trace holds card {index} with {copies} copies")
        if index <= last:
            raise ValueError("the end trace is not in strictly ascending card order")
        last = index
        trace.append((index, copies))
    return trace, at


def _refused(path, data: bytes) -> ValueError:
    older = {b"LSAMPLE4": "4", b"LSAMPLE3": "3", b"LSAMPLE2": "2"}.get(bytes(data[:8]))
    if older == "4":
        # 格式 4 的决定头没有质量块：同一套观测重采一遍就是格式 5，旧文件不作补读。
        tail = (": it holds solostone-samples/4, which is no longer read (the per-decision quality block was added in"
                " format 5) - resample with the current simulator")
    else:
        tail = f": it holds solostone-samples/{older}, which is no longer read" if older else ""
    return ValueError(f"{path}: not a {SAMPLE_FORMAT} file{tail}")


def _trailer_at(data: bytes, path, after_sentinel: int | None, games: int) -> int:
    """文件尾从哪一字节起（哨兵 -1 之后）。没有文件尾的（截断的）、文件尾不正好填满文件最后 44 个字节的都报错。"""
    if after_sentinel is None:
        raise ValueError(f"{path}: the file has no trailer; it is cut after {games} game(s)")
    if after_sentinel + TRAILER_BYTES > len(data):
        raise ValueError(f"{path}: the file ends inside the trailer: the layout is not the one this reader knows, or the file is cut")
    if after_sentinel + TRAILER_BYTES != len(data):
        raise ValueError(f"{path}: the trailer ends at byte {after_sentinel + TRAILER_BYTES} of {len(data)}:"
                         " the layout is not the one this reader knows")
    return after_sentinel


def _head(path, data: bytes):
    """文件头：卡表词表、原型词表（names/classes/shares/profiles）、说明；读完以后的位置。"""
    if data[:8] != MAGIC:
        raise _refused(path, data)
    at = 8
    try:
        width, at = _int32(data, at)
        if width != WIDTH:
            raise ValueError(f"{path}: {width} numbers per row, this reader knows {WIDTH}")
        count, at = _int32(data, at)
        vocab = []
        for _ in range(count):
            text, at = _string(data, at)
            vocab.append(text.decode("utf-8"))
        count, at = _int32(data, at)
        names, classes, shares, profiles = [], [], [], []
        for _ in range(count):
            text, at = _string(data, at)
            names.append(text.decode("utf-8"))
            text, at = _string(data, at)
            classes.append(text.decode("utf-8"))
            share, at = _int32(data, at)
            shares.append(share)
            profiles.append(np.frombuffer(data, dtype="<i2", count=PROFILE_LEN, offset=at).copy().tolist())
            at += PROFILE_LEN * 2
        tag, at = _string(data, at)
    except (ValueError, struct.error, IndexError) as error:
        # 头里就读不到的（截断的文件）和正文一样报 ValueError，说出停在哪一字节。
        raise ValueError(f"{path}: the file head stops at byte {at} of {len(data)} ({error}): the layout is not the one this"
                         " reader knows, or the file is cut") from None
    return vocab, dict(names=names, classes=classes, shares=shares, profiles=profiles), tag.decode("utf-8"), at


def _rows_block(data, at: int, rows: int, what: str):
    """一个状态行块的四列（全部卡的序号、全部第二卡、全部原型、全部的数），和读完以后的位置。
    文件里一块是先全部行的卡、再全部行的第二卡、全部行的原型、全部的数（每行 16 个）。"""
    try:
        block = np.frombuffer(data, dtype=np.uint8, count=rows * STATE_ROW_BYTES, offset=at)
    except ValueError as error:
        raise ValueError(f"the file ends inside a {what} that claims {rows} rows ({error})") from None
    return (block[:4 * rows].view("<i4").astype(np.int16), block[4 * rows:8 * rows].view("<i4").astype(np.int16),
            block[8 * rows:12 * rows].view("<i4").astype(np.int16), block[12 * rows:].view("<i2").reshape(rows, WIDTH),
            at + rows * STATE_ROW_BYTES)


def _action_block(data, at: int, rows: int):
    """一个动作块的三列（全部卡的序号、全部第二卡、全部的数）：动作行没有原型列。"""
    try:
        block = np.frombuffer(data, dtype=np.uint8, count=rows * ACTION_ROW_BYTES, offset=at)
    except ValueError as error:
        raise ValueError(f"the file ends inside an action block that claims {rows} rows ({error})") from None
    return (block[:4 * rows].view("<i4").astype(np.int16), block[4 * rows:8 * rows].view("<i4").astype(np.int16),
            block[8 * rows:].view("<i2").reshape(rows, WIDTH), at + rows * ACTION_ROW_BYTES)


def _decisions(data, at: int, count: int, into: dict, place: dict, game: int) -> int:
    """一局的决定写进 into：头（HEAD 的各列）、状态行四列、动作行三列、访问次数、逐动作均值、往后模拟结果、
    每个决定的行数（start / astart）。每个决定是头、状态行块（行数 int 加四列）、动作块（行数 int 加三列：
    动作行没有原型列）；答案是 -2 的决定尾巴上先有访问次数段（int 的个数把整段数完——个数正好是动作数是老形状，
    是 2×动作数 + 1 且哨兵 -1 在访问数之后是写侧开了逐动作均值的形状），往后模拟了几局的决定再有四个 int
    （终结、威胁、崩了、没打完；加起来不超过头里的 rollouts）。"""
    d0, r0, a0 = place["decisions"], place["rows"], place["arows"]
    into["start"][d0], into["astart"][d0] = r0, a0
    if count == 0:
        place["games"] += 1
        return at
    heads = np.empty(count, dtype=HEAD)
    written_rows = np.empty(count, dtype=np.int64)
    written_actions = np.empty(count, dtype=np.int64)
    for i in range(count):
        head = heads[i] = np.frombuffer(data, dtype=HEAD, count=1, offset=at)[0]
        at += HEAD_BYTES
        expected = FIXED_ROWS + ACTIVATION_ROWS + head["hand"] + head["mine"] + head["theirs"] + head["counts"]
        written, at = _int32(data, at)
        if written != expected:
            raise ValueError(f"a decision's state block holds {written} rows, its head says {expected}")
        card, card2, deck, num, at = _rows_block(data, at, written, "state block")
        into["card"][r0:r0 + written], into["card2"][r0:r0 + written] = card, card2
        into["deck"][r0:r0 + written], into["num"][r0:r0 + written] = deck, num
        written, at = _int32(data, at)
        if written != int(head["actions"]):
            raise ValueError(f"a decision's action block holds {written} rows, its head says {int(head['actions'])}")
        acard, acard2, anum, at = _action_block(data, at, written)
        into["acard"][a0:a0 + written], into["acard2"][a0:a0 + written] = acard, acard2
        into["anum"][a0:a0 + written] = anum
        if int(head["label"]) == -2:
            size, at = _int32(data, at)
            actions = int(head["actions"])
            block = np.frombuffer(data, dtype="<i4", count=size, offset=at).copy()
            at += size * 4
            # 访问段的个数：正好是动作数是老形状（只有访问数）；2×动作数 + 1 是写侧开了逐动作均值的形状
            # （访问数、哨兵 -1、每个动作一个 float32 均值）。都不是就不是这个写法写出来的。
            if size == actions:
                into["visits"][d0 + i], into["means"][d0 + i] = block, None
            elif size == 2 * actions + 1 and int(block[actions]) == -1:
                into["visits"][d0 + i] = block[:actions]
                into["means"][d0 + i] = block[actions + 1:].view("<f4")
            else:
                raise ValueError(f"a -2 decision's visit tail holds {size} ints for {actions} action(s)"
                                 + ("; the mean-values sentinel is not -1" if size == 2 * actions + 1 else ""))
        else:
            into["visits"][d0 + i] = None
            into["means"][d0 + i] = None
        if int(head["rollouts"]) > 0:
            roll = struct.unpack_from("<4i", data, at)
            at += 16
            if sum(roll) > int(head["rollouts"]):
                raise ValueError(f"a decision's rollout counts sum to {sum(roll)}, more than its {int(head['rollouts'])} rollouts")
        else:
            roll = (0, 0, 0, 0)
        for key, value in zip(("roll_finish", "roll_threat", "roll_crash", "roll_unfinished"), roll):
            into[key][d0 + i] = value
        written_rows[i] = expected
        written_actions[i] = written
        r0 += expected
        a0 += written
    d1 = d0 + count
    for key in ("label", "phase", "kind", "seat", "turn", "value", "hand", "mine", "theirs", "counts", "actions",
                "q_flags", "q_attempts", "q_completed", "q_refused", "q_voided", "q_fault", "q_dead", "q_unindexed"):
        into[key][d0:d1] = heads[key]
    into["roll_k"][d0:d1] = heads["rollouts"]
    into["game"][d0:d1] = game
    # 质量块的守恒（写侧也核）：分账不齐的文件不是这个写法写出来的。
    attempts = heads["q_attempts"].astype(np.int64)
    if (attempts != heads["q_completed"].astype(np.int64) + heads["q_refused"] + heads["q_dead"] + heads["q_voided"]).any() \
            or (heads["q_refused"] < 0).any() or (heads["q_dead"] < 0).any() or (heads["q_voided"] < 0).any() \
            or (heads["q_completed"] < 0).any() or (heads["q_fault"] < 0).any() or (heads["q_unindexed"] < 0).any():
        raise ValueError("a decision's quality block does not add up (attempts != completed + refused + dead + voided, or a"
                         " negative count)")
    into["start"][d0 + 1:d1 + 1] = np.cumsum(written_rows) + place["rows"]
    into["astart"][d0 + 1:d1 + 1] = np.cumsum(written_actions) + place["arows"]
    place.update(decisions=d1, rows=r0, arows=a0, games=place["games"] + 1)
    return at


def _walk(path, data: bytes, into: dict | None, place: dict, source: int = 0, seats=None) -> dict:
    """从第一局走到文件尾，一路核对布局。into 给了就把每一局写进这套列（place 是各列的绝对下标，写完往下挪）；
    没给只数尺寸（games、decisions、rows、arows、visits），不解块——seats 给了只数这几个座位的决定（建缓存前量尺寸用），
    记录照旧全数。读不到、对不上的都报 ValueError，说出停在哪一字节。
    返回尺寸、文件头（卡表词表、原型词表、说明）、文件尾的位置和文件尾的九个数。"""
    vocab, arch, tag, at = _head(path, data)
    games = decisions = rows = arows = visits = ameans = 0
    trailer = None
    try:
        while True:
            number, at = _int32(data, at)
            if number == -1:                         # 文件尾的哨兵：最后一局之后
                trailer = at
                break
            finished, winner, turns, decided, mine_arch, their_arch = struct.unpack_from("<6i", data, at)
            finished, quality = game_status(finished)
            at += 24
            if into is not None:
                into["mine_profile"][place["games"]] = np.frombuffer(data, dtype="<i2", count=PROFILE_LEN, offset=at)
            at += PROFILE_LEN * 2
            if into is not None:
                into["stats"][place["games"]] = np.frombuffer(data, dtype="<i4", count=STATS, offset=at)
            at += STATS * 4
            seed, first = struct.unpack_from("<2i", data, at)
            at += 8
            mine_deck, at = _string(data, at)
            their_deck, at = _string(data, at)
            pairs, at = _int32(data, at)
            trace, at = _trace(data, at, pairs)
            count, at = _int32(data, at)
            if into is not None:
                game = place["games"]
                into["winner"][game], into["finished"][game], into["turns"][game] = winner, finished, turns
                into["quality"][game] = quality
                into["mine_arch"][game], into["their_arch"][game], into["source"][game] = mine_arch, their_arch, source
                into["seed"][game], into["first"][game] = seed, first
                into["my_deck"][game], into["their_deck"][game], into["trace"][game] = (mine_deck.decode("utf-8"),
                                                                                        their_deck.decode("utf-8"), trace)
                at = _decisions(data, at, count, into, place, game)
            else:
                for _ in range(count):
                    head = struct.unpack_from("<6if6i", data, at)
                    at += HEAD_BYTES
                    held = FIXED_ROWS + ACTIVATION_ROWS + head[7] + head[8] + head[9] + head[10]
                    at += 4 + held * STATE_ROW_BYTES + 4 + head[11] * ACTION_ROW_BYTES
                    size = qsize = 0
                    if head[4] == -2:                # 答案是访问次数：个数把整段数完；个数 = 2×动作数 + 1 是开了逐动作均值的形状
                        size, at = _int32(data, at)
                        at += 4 * size
                        if size == 2 * head[11] + 1:
                            size, qsize = head[11], head[11]
                        elif size != head[11]:
                            raise ValueError(f"a -2 decision's visit tail holds {size} ints for {head[11]} action(s)")
                    if head[12] > 0:                 # 往后模拟了几局：四个 int
                        at += 16
                    if seats is None or head[1] in seats:
                        decisions += 1
                        rows += held
                        arows += head[11]
                        visits += size
                        ameans += qsize
            games += 1
    except (ValueError, struct.error, IndexError) as error:
        raise ValueError(f"{path}: the games stop at byte {at} of {len(data)} ({error}): the layout is not the one this reader knows,"
                         " or the file is cut") from None
    trailer = _trailer_at(data, path, trailer, games)
    return dict(games=games, decisions=decisions, rows=rows, arows=arows, visits=visits, ameans=ameans, trailer=trailer,
                run=dict(zip(TRAILER_FIELDS, struct.unpack_from("<7i2q", data, trailer))), vocab=vocab, arch=arch, tag=tag)


def measure(path, seats=None) -> dict:
    """一份文件的尺寸：几份记录、几个决定、几行状态行、几行动作行、几个访问次数的 int、几个逐动作搜索均值，加上文件头
    （卡表词表、原型词表、说明）和文件尾（run）。只走每局的头和每个决定的头，不解块；没有文件尾的（截断的）文件在这里
    就报错。seats 给了只数这几个座位的决定（记录照旧全数）。整个文件先读进内存（一份四百兆）。"""
    return _walk(Path(path), Path(path).read_bytes(), None, _place(), seats=seats)


def head(path, window: int = 1 << 20) -> tuple[list, dict, str]:
    """只读文件头（卡表词表、原型词表、说明），不解正文：冻结清单从这里取每份文件说明里的 sim=、model= 令牌。
    文件头的长度随词表走，先读 window 个字节，头没读完再整份读进来（一份四百兆，词表异常长的时候才会走到）。"""
    path = Path(path)
    with path.open("rb") as handle:
        data = handle.read(window)
    try:
        vocab, arch, tag, _ = _head(path, data)
    except (IndexError, struct.error, ValueError):
        # 前缀不够（串、int、画像读出了缓冲）就整份读进来再读一遍；真不是样本文件的在第二遍照旧报出来。
        vocab, arch, tag, _ = _head(path, path.read_bytes())
    return vocab, arch, tag


def _empty(plan: dict) -> dict:
    """按尺寸分配的全部列（load 分配一次；read 自己读一份文件时也走这里）。"""
    rows, arows, decisions, games = plan["rows"], plan["arows"], plan["decisions"], plan["games"]
    out = {key: np.zeros(rows, dtype=np.int16) for key in ROW_COLUMNS}
    out["num"] = np.zeros((rows, WIDTH), dtype=np.int16)
    out.update({key: np.zeros(arows, dtype=np.int16) for key in ACTION_COLUMNS})
    out["anum"] = np.zeros((arows, WIDTH), dtype=np.int16)
    out["start"], out["astart"] = np.zeros(decisions + 1, dtype=np.int64), np.zeros(decisions + 1, dtype=np.int64)
    out.update({key: np.zeros(decisions, dtype=dtype) for key, dtype in DECISION_TYPES.items()})
    out["visits"] = np.empty(decisions, dtype=object)
    out["means"] = np.empty(decisions, dtype=object)
    out.update({key: np.zeros(games, dtype=dtype) for key, dtype in GAME_TYPES.items()})
    out["mine_profile"] = np.zeros((games, PROFILE_LEN), dtype=np.int16)
    out["stats"] = np.zeros((games, STATS), dtype=np.int32)
    for key in GAME_BOXES:
        out[key] = np.empty(games, dtype=object)
    return out


def _place() -> dict:
    """读到哪儿了：各列的绝对下标（几份文件共用一套列时接着上一份往下写）。"""
    return dict(rows=0, arows=0, decisions=0, games=0)


def _views(into: dict, place: dict) -> dict:
    """这套列里已经写了的那一段（read 自己分配、只读一份文件时交给调用方）。"""
    rows, arows, decisions, games = place["rows"], place["arows"], place["decisions"], place["games"]
    out = {key: into[key][:rows] for key in ROW_COLUMNS}
    out["num"] = into["num"][:rows]
    out.update({key: into[key][:arows] for key in ACTION_COLUMNS})
    out["anum"] = into["anum"][:arows]
    out["start"], out["astart"] = into["start"][:decisions + 1], into["astart"][:decisions + 1]
    out.update({key: into[key][:decisions] for key in DECISION_TYPES})
    out["visits"] = into["visits"][:decisions]
    out["means"] = into["means"][:decisions]
    out.update({key: into[key][:games] for key in GAME_TYPES})
    out.update({key: into[key][:games] for key in ("mine_profile", "stats", *GAME_BOXES)})
    return out


def read(path: str | Path, vocab_out: list | None = None, arch_out: dict | None = None, source: int = 0,
         into: dict | None = None, place: dict | None = None) -> tuple[list, str, dict | None, dict]:
    """读一份文件：卡表词表、说明、各列、文件尾。文件尾是 run：TRAILER_FIELDS 里那九个数。
    arch_out 拿到原型词表（names/classes/shares/profiles 四个清单，profiles 是每条原型的 52 个画像数）。
    source 是这一份的序号，记在它的每一局上。
    into / place 给了就写进这套已经分配好的列（load 的做法），各列回 None；
    不给就自己按 measure 的尺寸分配一套，各列是这一份文件的。整个文件先读进内存（一份四百兆）。"""
    path = Path(path)
    data = path.read_bytes()
    vocab, arch, tag, _ = _head(path, data)
    own = into is None
    if own:
        into, place = _empty(measure(path)), _place()
    walked = _walk(path, data, into, place, source)
    if vocab_out is not None and not vocab_out:
        vocab_out.extend(vocab)
    if arch_out is not None and not arch_out:
        arch_out.update(arch)
    return vocab, tag, (_views(into, place) if own else None), walked["run"]


def files_in(directory) -> list[Path]:
    """目录里的样本文件：.ls5、.ls4、.ls3、.ls2 四种名字都找，按开头的 8 个字节认。
    旧格式的文件在这里就报错：不再读（格式 4 没有决定头的质量块，重采一遍就是格式 5）。"""
    directory = Path(directory)
    found = sorted({*directory.glob("*.ls5"), *directory.glob("*.ls4"), *directory.glob("*.ls3"), *directory.glob("*.ls2")})
    good, stale = [], []
    for path in found:
        with path.open("rb") as handle:
            magic = handle.read(8)
        (good if magic == MAGIC else stale).append(path)
    if stale:
        raise ValueError(f"{directory}: {', '.join(path.name for path in stale)} hold solostone-samples/2, /3 or /4,"
                         " which are no longer read (resample with the current simulator)")
    return good


def load(paths, seats=None, cache=True, *, corpus_hash=None) -> Samples:
    """读几份文件，合成一个 Samples；每份文件的文件尾按 load 的次序收进 run。seats 给了就只要这几个座位的决定（1、2）。
    cache（缺省）先看磁盘缓存：这份文件清单见过就直接内存映射，没见过就流式地建一份（cached）。建不了（建不了目录、
    写不了）就退回整份解码进内存。cache 为假也解码进内存（decode）。"""
    paths = [paths] if isinstance(paths, (str, Path)) else list(paths)
    if not paths:
        raise ValueError("no sample files")
    for path in paths:                                             # 先说清楚文件在不在，别让缓存的报错盖住它
        if not os.path.isfile(path):
            raise FileNotFoundError(f"{path}: no such sample file")
    seats = [int(x) for x in seats] if seats else None
    if cache:
        home = cache_root()
        if home is not None:
            try:
                # 内容锁不能命中同路径、同长度、同修改时间的旧解码结果。
                return cached(paths, seats, home if corpus_hash is None else Path(home) / corpus_hash)
            except OSError as error:                # 缓存建不了、写不了：不挡训练，退回解码进内存
                print(f"sample cache unusable ({error}): decoding into memory", file=sys.stderr, flush=True)
    return decode(paths, seats)


def decode(paths, seats=None) -> Samples:
    """整份解码进内存：先量尺寸（座位筛选之后）、按尺寸分配一次，再一份一份经 _decode_files 解码直接写进去——内存里
    任何时刻只有最终的列和正在读的那一份文件。词表并集和缓存构建同一条解码路（_decode_files）：词表不同的文件按卡牌 ID
    换到并集下标，不再拒收。"""
    paths = [paths] if isinstance(paths, (str, Path)) else list(paths)
    seats = [int(x) for x in seats] if seats else None
    plans = [measure(path, seats) for path in paths]
    union = _union_of(plans)
    plan = {key: sum(piece[key] for piece in plans) for key in ("games", "decisions", "rows", "arows")}
    into, place = _empty(plan), _place()
    tags, runs = [], []
    for _, path, tag, run, columns in _decode_files(paths, seats, union):
        _append_columns(into, columns, place)
        tags.append(f"{Path(path).name}:{tag}")
        runs.append(run)
        del columns
    vocab, arch = _vocab_and_arch(plans, union)
    names, classes, shares, profiles = (arch.get(key, []) for key in ("names", "classes", "shares", "profiles"))
    return Samples(
        vocab=vocab, tag="; ".join(tags),
        **{key: into[key] for key in (*ROW_COLUMNS, "num", "start", *ACTION_COLUMNS, "anum", "astart", *DECISION_TYPES, *GAME_TYPES)},
        visits=into["visits"], means=into["means"], mine_profile=into["mine_profile"], stats=into["stats"], my_deck=into["my_deck"],
        their_deck=into["their_deck"], trace=into["trace"], arch_names=list(names), arch_classes=list(classes),
        arch_shares=list(shares), arch_profiles=np.array(profiles, dtype=np.int16).reshape(-1, PROFILE_LEN), run=runs)


def _decode_files(paths, seats, union):
    """一条解码路径（缓存构建 _build 和内存解码 decode 共用）：一份文件一份文件地解码，按 seats 只留这些座位，
    词表不同的按卡牌 ID 换到并集下标（union 是 _union_of 的结果）。yield (source, path, tag, run, columns)：
    columns 是这一份文件的全部列；调用方写完一份就放掉它，内存里任何时刻只有一份文件解码出来的列。"""
    luts = union["luts"]
    for source, path in enumerate(paths):
        _, tag, columns, run = read(path, source=source)
        if seats:
            columns = _only_seats(columns, seats)
        if luts[source] is not None:
            card_lut, arch_lut = luts[source]
            for key in ("card", "card2", "acard", "acard2"):
                columns[key] = _apply_lut(card_lut, columns[key])
            if arch_lut is not None:
                columns["deck"] = _apply_lut(arch_lut, columns["deck"])
        yield source, path, tag, run, columns


def _vocab_and_arch(plans, union) -> tuple[list, dict]:
    """合并后的卡牌词表和原型表：词表都一样就用第一份的（数组照旧），有差异就是用并集。"""
    if union["mixed"]:
        return list(union["vocab"]), union["arch"]
    return list(plans[0]["vocab"]), plans[0]["arch"]


def _append_columns(into: dict, c: dict, place: dict) -> None:
    """把一份解码出来的列（c）接着写进内存里合并的列（into）：局号和起止行都挪到它前面那些文件之后。
    和缓存构建的 _append 做的是同一件事，只是写到内存里分开的列。"""
    d, g, r, a = len(c["label"]), len(c["winner"]), len(c["card"]), len(c["acard"])
    if d:
        at, rows, arows = place["decisions"], place["rows"], place["arows"]
        into["start"][at:at + d + 1] = c["start"] + rows
        into["astart"][at:at + d + 1] = c["astart"] + arows
        for key in DECISION_TYPES:
            into[key][at:at + d] = c[key]
        into["game"][at:at + d] = c["game"] + place["games"]
        into["visits"][at:at + d] = c["visits"]
        into["means"][at:at + d] = c["means"]
        for key in ROW_COLUMNS:
            into[key][rows:rows + r] = c[key]
        into["num"][rows:rows + r] = c["num"]
        for key in ACTION_COLUMNS:
            into[key][arows:arows + a] = c[key]
        into["anum"][arows:arows + a] = c["anum"]
    if g:
        at = place["games"]
        for key in GAME_TYPES:
            into[key][at:at + g] = c[key]
        into["mine_profile"][at:at + g] = c["mine_profile"]
        into["stats"][at:at + g] = c["stats"]
        into["my_deck"][at:at + g] = c["my_deck"]
        into["their_deck"][at:at + g] = c["their_deck"]
        into["trace"][at:at + g] = c["trace"]
    place.update(rows=place["rows"] + r, arows=place["arows"] + a, decisions=place["decisions"] + d, games=place["games"] + g)


def _only_seats(into: dict, seats: list) -> dict:
    """只要这几个座位的决定：按决定切，状态行和动作行跟着各自的决定切；局不重编号（下标还是文件里的记录号）。"""
    keep = np.isin(into["seat"], seats)
    if keep.all():
        return into
    lengths, action_lengths = np.diff(into["start"]), np.diff(into["astart"])
    rows, arows = np.repeat(keep, lengths), np.repeat(keep, action_lengths)
    for key in ROW_COLUMNS:
        into[key] = into[key][rows]
    into["num"] = into["num"][rows]
    for key in ACTION_COLUMNS:
        into[key] = into[key][arows]
    into["anum"] = into["anum"][arows]
    for key in DECISION_TYPES:
        into[key] = into[key][keep]
    into["visits"] = into["visits"][keep]
    into["means"] = into["means"][keep]
    into["start"] = np.concatenate([[0], np.cumsum(lengths[keep])]).astype(np.int64)
    into["astart"] = np.concatenate([[0], np.cumsum(action_lengths[keep])]).astype(np.int64)
    return into


# ---- 磁盘缓存 ---------------------------------------------------------------------------------

def cache_root():
    """缓存的根目录：环境变量 SOLOSTONE_SAMPLE_CACHE 给了目录就用它（off、0、no、空：关掉），没给是仓库的 private/train-run/cache。"""
    given = os.environ.get("SOLOSTONE_SAMPLE_CACHE")
    if given is not None:
        return None if given.strip().lower() in ("off", "0", "no", "") else Path(given)
    return CACHE_HOME


class Ragged:
    """定长文件里的变长数组：答案是访问次数的那串 int（dtype 默认 int32）和逐动作搜索均值的那串 float32。
    data 是 [全部的项]，offset[i] 是第 i 个决定的第一项在 data 的第几项，has 说哪些决定有这样一串（其余是 None）。
    按下标取的时候才解出来，读法和原来的 object 数组一样（s.visits[i] / s.means[i] 是一个数组或 None）；只读。"""

    def __init__(self, data, offset, has, dtype=np.int32):
        self.data, self.offset, self.has, self.dtype = data, offset, np.asarray(has, dtype=bool), dtype

    def __len__(self) -> int:
        return len(self.has)

    def one(self, i: int):
        i = int(i)
        if i < 0:
            i += len(self)
        if not 0 <= i < len(self):
            raise IndexError("ragged index out of range")
        return np.array(self.data[self.offset[i]:self.offset[i + 1]], dtype=self.dtype) if self.has[i] else None

    def __getitem__(self, key):
        if np.ndim(key) == 0:
            return self.one(key)
        key = np.asarray(key)
        picked = np.nonzero(key)[0] if key.dtype == bool else key.astype(np.int64).reshape(-1)
        out = np.empty(len(picked), dtype=object)
        for j, i in enumerate(picked):
            out[j] = self.one(i)
        return out.reshape(np.shape(key))

    def __setitem__(self, key, value):
        raise TypeError("a sample cache is read-only")


def _release_pages(table) -> None:
    """把一个内存映射数组占的页从进程的工作集里放出去。Windows 上是 VirtualUnlock（它回「没锁住」，可工作集确实降下来：
    2 GB 的映射量过，工作集 2 GB → 0.03 GB，再读一遍是软缺页）；类 Unix 是 madvise(MADV_DONTNEED)。做不到就算了。"""
    mapping = getattr(table, "_mmap", None)
    if mapping is None:
        return
    try:
        if sys.platform == "win32":
            import ctypes
            ctypes.windll.kernel32.VirtualUnlock.argtypes = [ctypes.c_void_p, ctypes.c_size_t]
            ctypes.windll.kernel32.VirtualUnlock(np.frombuffer(mapping, dtype=np.uint8).ctypes.data, len(mapping))
        elif hasattr(mapping, "madvise"):
            mapping.madvise(mmap.MADV_DONTNEED)
    except (OSError, ValueError, AttributeError):
        pass


def _digest(paths, seats) -> tuple[str, str, list]:
    """（身份, 全摘要, 文件表）。身份只看文件在哪、要哪几个座位、缓存的版本：同一份清单的缓存都在同一个前缀下；
    全摘要还看每个文件的大小和修改时间，记在 manifest.json 里。缓存目录名是身份加全摘要的前 16 位：内容换了就是
    另一个目录，旧的删掉（_sweep）。"""
    files = []
    for path in paths:
        stat = os.stat(path)
        files.append([str(Path(path).resolve()), stat.st_size, stat.st_mtime_ns])
    base = json.dumps([CACHE_VERSION, MAGIC.decode("ascii"), seats, [row[0] for row in files]], ensure_ascii=False)
    full = json.dumps(files)
    return hashlib.blake2b(base.encode("utf-8"), digest_size=12).hexdigest(), \
        hashlib.blake2b((base + full).encode("utf-8"), digest_size=24).hexdigest(), files


def _drop(path) -> None:
    if os.path.lexists(path):
        shutil.rmtree(path, ignore_errors=True)


def _manifest(directory) -> dict | None:
    try:
        return json.loads((Path(directory) / "manifest.json").read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return None


def _complete(directory, manifest) -> bool:
    return all((Path(directory) / name).is_file() and (Path(directory) / name).stat().st_size == size
               for name, size in manifest.get("arrays", {}).items())


def _sweep(parent, name, keep) -> None:
    """同一份清单、别的内容的缓存目录删掉。删不掉的——有进程还映射着它，Windows 上打开着的文件删不了——能删的先删，
    剩下的留给下一次见到这份清单的时候（每次加载都扫一遍）。正在建的目录（<清单>.building-<pid>）建好就改名了：
    哪一份清单的都一样，里面的文件一个钟头没动过的是崩了留下的，扫掉；刚动过的（别的进程正在建）不动。"""
    try:
        same = [path for path in parent.glob(f"{name}-*") if ".building-" not in path.name]
        building = list(parent.glob("*.building-*"))
    except OSError:
        return
    for sibling in same:
        if sibling != keep:
            _drop(sibling)
    for sibling in building:
        try:
            touched = max(path.stat().st_mtime for path in sibling.iterdir())
        except (OSError, ValueError):
            continue                                   # 读不到、还是空的：当作正在建
        if time.time() - touched >= STALE_BUILD_SECONDS:
            _drop(sibling)


def cached(paths, seats, home) -> Samples:
    """走缓存：目录名是这份清单的身份加内容（大小、修改时间）的摘要，目录在、数组文件齐就内存映射；没有就建一份，
    然后把同一份清单的旧目录扫掉。换了内容的缓存写到新目录而不是原地重建：旧目录可能还有进程映射着，删不掉时
    原地重建会失败、退回整份解码进内存。"""
    name, digest, files = _digest(paths, seats)
    parent = Path(home) / f"samples-5-v{CACHE_VERSION}"
    directory = parent / f"{name}-{digest[:16]}"
    manifest = _manifest(directory)
    _sweep(parent, name, directory)
    if manifest is None or manifest.get("digest") != digest or not _complete(directory, manifest):
        _drop(directory)
        if VERBOSE:
            print(f"sample cache: building {directory} for {len(paths)} file(s)", flush=True)
        _build(directory, paths, seats, digest, files)
        manifest = _manifest(directory)
    elif VERBOSE:
        print(f"sample cache: reusing {directory} ({manifest['plan']['decisions']:,} decisions from {len(paths)} file(s))", flush=True)
    return _open(directory, manifest)


def _append(store: dict, c: dict, place: dict) -> None:
    """把一份文件解码出来的列（c）接在缓存（store）的后面：place 是各列已经写到哪了，写完往下挪。"""
    d, g, r, a = len(c["label"]), len(c["winner"]), len(c["card"]), len(c["acard"])
    if d:
        state = store["state"][place["rows"]:place["rows"] + r]
        state[:, 0], state[:, 1], state[:, 2], state[:, 3:] = c["card"], c["card2"], c["deck"], c["num"]
        action = store["action"][place["arows"]:place["arows"] + a]
        action[:, 0], action[:, 1], action[:, 2:] = c["acard"], c["acard2"], c["anum"]
        at, v0 = place["decisions"], place["visits"]
        store["start"][at:at + d + 1] = c["start"] + place["rows"]
        store["astart"][at:at + d + 1] = c["astart"] + place["arows"]
        for key in DECISION_TYPES:
            store[key][at:at + d] = c[key]
        if d:
            store["game"][at:at + d] = c["game"] + place["games"]        # 局号接着前面的文件数（解码时每份文件从 0 起）
        sizes, qsizes = np.zeros(d, dtype=np.int64), np.zeros(d, dtype=np.int64)
        where, qwhere = v0, place["ameans"]
        q0 = qwhere                                   # 均值偏移的基点是这段的起点（qwhere 会在循环里推进）
        for i in np.nonzero(c["label"] == -2)[0]:
            visits = np.asarray(c["visits"][i], dtype=np.int32)
            sizes[i] = len(visits)
            store["visits"][where:where + len(visits)] = visits
            where += len(visits)
            if c["means"][i] is not None:
                means = np.asarray(c["means"][i], dtype=np.float32)
                qsizes[i] = len(means)
                store["ameans"][qwhere:qwhere + len(means)] = means
                qwhere += len(means)
        store["visits_offset"][at:at + d + 1] = np.concatenate([[0], np.cumsum(sizes)]) + v0
        store["ameans_offset"][at:at + d + 1] = np.concatenate([[0], np.cumsum(qsizes)]) + q0
        place["visits"] = where
        place["ameans"] = qwhere
    if g:
        at = place["games"]
        for key in GAME_TYPES:
            store[key][at:at + g] = c[key]
        store["mine_profile"][at:at + g] = c["mine_profile"]
        store["stats"][at:at + g] = c["stats"]
    place.update(rows=place["rows"] + r, arows=place["arows"] + a, decisions=place["decisions"] + d, games=place["games"] + g)


def _remap_lut(vocab: list, union_pos: dict) -> np.ndarray:
    """一份文件的词表 → 并集下标的查表：lut[文件下标 + 32768] = 并集下标；-1（「没有卡」）落到 lut[32767]，保持 -1。
    填不满的哨兵是 -32000：一份文件的行只会用它自己词表里的下标，正常到不了哨兵，到了就是并集漏了 ID，立刻断言。"""
    lut = np.full(1 << 16, -32000, dtype=np.int64)
    lut[(-1) + 32768] = -1
    for k, cid in enumerate(vocab):
        lut[k + 32768] = union_pos[cid]
    return lut


def _apply_lut(lut: np.ndarray, column: np.ndarray) -> np.ndarray:
    if len(column) == 0:
        return column
    out = lut[np.asarray(column, dtype=np.int64) + 32768].astype(np.int16)
    if int(out.min()) < -1:
        raise ValueError("vocabulary union missed a card id: a row names a card its file's own vocabulary does not list")
    return out


def _union_of(plans: list) -> dict:
    """几份文件的词表并集：第一份的原序在前，别的文件多出来的 ID（原型名同理，画像、份额、职业取第一次出现的那份）
    接在后面；每份文件一张查表（卡牌与原型各一张），词表相同的组合查表是 None。没有任何差异时 mixed 是 False，
    两条加载路径（缓存、内存解码）都照老路走，数组逐字节不变。"""
    union_vocab = list(plans[0]["vocab"])
    union_pos = {cid: i for i, cid in enumerate(union_vocab)}
    arch_names = list(plans[0]["arch"]["names"])
    arch_pos = {name: i for i, name in enumerate(arch_names)}
    arch_classes, arch_shares = list(plans[0]["arch"]["classes"]), list(plans[0]["arch"]["shares"])
    arch_profiles = list(plans[0]["arch"]["profiles"])
    mixed = any(plan["vocab"] != plans[0]["vocab"] or plan["arch"]["names"] != plans[0]["arch"]["names"]
                for plan in plans[1:])
    luts: list = []
    for plan in plans:
        if plan["vocab"] == plans[0]["vocab"] and plan["arch"]["names"] == plans[0]["arch"]["names"]:
            luts.append(None)
            continue
        for cid in plan["vocab"]:
            if cid not in union_pos:
                union_pos[cid] = len(union_vocab)
                union_vocab.append(cid)
        for k, name in enumerate(plan["arch"]["names"]):
            if name not in arch_pos:
                arch_pos[name] = len(arch_names)
                arch_names.append(name)
                arch_classes.append(plan["arch"]["classes"][k])
                arch_shares.append(plan["arch"]["shares"][k])
                arch_profiles.append(plan["arch"]["profiles"][k])
        # 没有原型表的文件（写样本时没给 arch）deck 列没有意义，不换算。
        arch_lut = None if not plan["arch"]["names"] else _remap_lut(plan["arch"]["names"], arch_pos)
        luts.append((_remap_lut(plan["vocab"], union_pos), arch_lut))
    mixed_arch = dict(names=arch_names, classes=arch_classes, shares=arch_shares,
                      profiles=[[int(x) for x in row] for row in arch_profiles])
    return dict(vocab=union_vocab, arch=mixed_arch, mixed=mixed, luts=luts)


def _build(directory, paths, seats, digest, files) -> None:
    """流式地建一份缓存：先只走头量出尺寸（座位筛选之后的），按尺寸用 open_memmap 建好各个 .npy，再一份文件一份文件地
    解码，把这个文件的块写进去就放掉——内存里任何时刻只有一份文件解码出来的列。建在旁边的临时目录里，好了改名；
    中途出错就把临时目录删掉，不留半份。
    词表不同的文件不再拒收：引擎换了（别名并掉、新卡进来）之后，第 0 轮和第 1 轮的样本天然是两套词表，
    而每份文件头里都带着自己的字典——按卡牌 ID 换算到并集就是安全的。并集的次序：第一份文件的词表原序在前，后面的文件
    多出来的 ID 按各自次序接在后面；原型同理（画像、份额、职业取第一次出现的那份）。词表相同的组合不建并集、不过查表，
    数组和原来逐字节一样，老缓存照用。"""
    plans = [measure(path, seats) for path in paths]
    union = _union_of(plans)
    plan = {key: sum(piece[key] for piece in plans) for key in ("games", "decisions", "rows", "arows", "visits", "ameans")}
    shapes = {"state": (plan["rows"], STATE_WIDTH), "action": (plan["arows"], ACTION_WIDTH), "visits": (plan["visits"],),
              "ameans": (plan["ameans"],), "visits_offset": (plan["decisions"] + 1,), "ameans_offset": (plan["decisions"] + 1,),
              "start": (plan["decisions"] + 1,), "astart": (plan["decisions"] + 1,),
              "mine_profile": (plan["games"], PROFILE_LEN), "stats": (plan["games"], STATS)}
    shapes.update({key: (plan["decisions"],) for key in DECISION_TYPES})
    shapes.update({key: (plan["games"],) for key in GAME_TYPES})
    dtypes = {"state": np.int16, "action": np.int16, "visits": np.int32, "ameans": np.float32, "visits_offset": np.int64,
              "ameans_offset": np.int64, "start": np.int64, "astart": np.int64, "mine_profile": np.int16, "stats": np.int32,
              **DECISION_TYPES, **GAME_TYPES}
    directory = Path(directory)
    directory.parent.mkdir(parents=True, exist_ok=True)
    building = directory.with_name(f"{directory.name}.building-{os.getpid()}")
    _drop(building)
    building.mkdir()
    try:
        store = {key: np.lib.format.open_memmap(building / f"{key}.npy", mode="w+", dtype=dtypes[key],
                                                shape=(max(shape[0], 1), *shape[1:]))      # 空的数组也占一项：空文件映射不了
                 for key, shape in shapes.items()}
        place, tags, runs, decks, traces = dict(rows=0, arows=0, decisions=0, games=0, visits=0, ameans=0), [], [], [], []
        for _, path, tag, run, columns in _decode_files(paths, seats, union):
            _append(store, columns, place)
            tags.append(f"{Path(path).name}:{tag}")
            runs.append(run)
            decks.append((columns["my_deck"].tolist(), columns["their_deck"].tolist()))
            traces.append([[list(pair) for pair in trace] for trace in columns["trace"]])
            del columns                                               # 这一份的列放掉，再读下一份
            for key in BULK:
                store[key].flush()                                    # 脏页早点落盘，不攒在内存里
                _release_pages(store[key])                            # 落了盘的页从工作集里放出去：建多大的缓存，进程都只占一份文件的量
        for key in store:
            store[key].flush()
        sizes = {f"{key}.npy": (building / f"{key}.npy").stat().st_size for key in shapes}
        del store
        vocab, arch = _vocab_and_arch(plans, union)
        meta = dict(vocab=vocab, arch=arch, tag="; ".join(tags), run=runs, plan=plan, seats=seats,
                    my_deck=[d for pair in decks for d in pair[0]], their_deck=[d for pair in decks for d in pair[1]],
                    trace=[t for piece in traces for t in piece], shapes={key: list(shape) for key, shape in shapes.items()})
        (building / "meta.json").write_text(json.dumps(meta, ensure_ascii=False), encoding="utf-8")
        (building / "manifest.json").write_text(json.dumps(dict(
            digest=digest, version=CACHE_VERSION, seats=seats, files=files, plan=plan, arrays=sizes,
            created=time.strftime("%Y-%m-%d %H:%M:%S")), ensure_ascii=False, indent=1), encoding="utf-8")
        try:
            os.replace(building, directory)
        except OSError:
            if _manifest(directory) is None:              # 别的进程刚建好同一份就用它的，否则照实报错
                raise
            _drop(building)
    except BaseException:
        _drop(building)
        raise


def _open(directory, manifest) -> Samples:
    """把一份建好的缓存读成一个 Samples：三个大的内存映射（按真实的形状切出来），其余的读进内存。"""
    directory = Path(directory)
    meta = json.loads((directory / "meta.json").read_text(encoding="utf-8"))
    bulk = {key: np.load(directory / f"{key}.npy", mmap_mode="r")[tuple(slice(0, n) for n in meta["shapes"][key])] for key in BULK}
    small = {Path(name).stem: np.load(directory / name)[tuple(slice(0, n) for n in meta["shapes"][Path(name).stem])]
             for name in manifest["arrays"] if Path(name).stem not in BULK}
    state, action = bulk["state"], bulk["action"]
    trace = np.empty(len(meta["trace"]), dtype=object)                  # 每局一个 (卡, 张数) 元组的清单，和解码出来的一样
    trace[:] = [list(map(tuple, pairs)) for pairs in meta["trace"]]
    return Samples(
        vocab=meta["vocab"], tag=meta["tag"], card=state[:, 0], card2=state[:, 1], deck=state[:, 2], num=state[:, 3:],
        acard=action[:, 0], acard2=action[:, 1], anum=action[:, 2:],
        **{key: small[key] for key in ("start", "astart", *DECISION_TYPES, *GAME_TYPES)},
        visits=Ragged(bulk["visits"], small["visits_offset"], small["label"] == -2),
        # 逐动作均值（ameans_offset 的差 > 0 的决定才有，其余 None——写侧只给 -2 决定写，且每条都是整长的动作数）。
        means=Ragged(bulk["ameans"], small["ameans_offset"], np.diff(small["ameans_offset"]) > 0, np.float32),
        mine_profile=small["mine_profile"], stats=small["stats"],
        my_deck=np.array(meta["my_deck"], dtype=object), their_deck=np.array(meta["their_deck"], dtype=object), trace=trace,
        arch_names=list(meta["arch"]["names"]), arch_classes=list(meta["arch"]["classes"]), arch_shares=list(meta["arch"]["shares"]),
        arch_profiles=np.array(meta["arch"]["profiles"], dtype=np.int16).reshape(-1, PROFILE_LEN), run=meta["run"],
        state_table=state, action_table=action, cache=str(directory))


# ---- 路线标签 -----------------------------------------------------------------------------

def _count(traces) -> dict:
    """每张卡在几局里打出过。"""
    out: dict = {}
    for trace in traces:
        for card, _ in trace:
            out[card] = out.get(card, 0) + 1
    return out


def _matrix(traces, turns, cards) -> np.ndarray:
    """特征（float [局数, 列数]）：特征卡各打出几张，最后一列是回合数。"""
    where = {card: j for j, card in enumerate(cards)}
    x = np.zeros((len(traces), len(cards) + 1), dtype=np.float64)
    for row, trace in enumerate(traces):
        for card, copies in trace:
            j = where.get(card)
            if j is not None:
                x[row, j] = copies
    x[:, -1] = turns
    return x


def _gaps(z: np.ndarray, centres: np.ndarray) -> np.ndarray:
    """每一行到每个中心的距离平方 [行数, 类数]。"""
    return np.maximum((z * z).sum(1)[:, None] - 2 * z @ centres.T + (centres * centres).sum(1)[None], 0.0)


def _nearest(z: np.ndarray, centres: np.ndarray) -> np.ndarray:
    return _gaps(z, centres).argmin(1)


def _draw(rng: np.random.Generator, gap: np.ndarray) -> int:
    """按距离平方为权重抽一行（k-means++ 的起心）；距离全是 0 就均匀抽。"""
    return int(rng.choice(len(gap), p=gap / gap.sum())) if gap.sum() > 0 else int(rng.integers(len(gap)))


def _kmeans(z: np.ndarray, classes: int, rng: np.random.Generator, restarts: int = 8, rounds: int = 100):
    """k-means：k-means++ 起心，restarts 次取组内平方和最小的那一次；空掉的类拿离自己中心最远的那一行重起。
    返回 (centres [类数, 列数], labels [行数], inertia)。"""
    best = None
    for _ in range(restarts):
        centres = z[rng.integers(len(z))][None]
        for _ in range(1, classes):
            centres = np.concatenate([centres, z[_draw(rng, _gaps(z, centres).min(1))][None]])
        for _ in range(rounds):
            gap = _gaps(z, centres)
            labels = gap.argmin(1)
            fresh = np.array([z[labels == k].mean(0) if np.any(labels == k) else z[gap.min(1).argmax()] for k in range(classes)])
            settled = np.allclose(fresh, centres)
            centres = fresh
            if settled:
                break
        labels = _nearest(z, centres)
        inertia = float(_gaps(z, centres)[np.arange(len(z)), labels].sum())
        if best is None or inertia < best[2]:
            best = (centres, labels, inertia)
    return best


def _spread(z: np.ndarray, upto: int, rng: np.random.Generator) -> list:
    """类数 1 到 upto 各自的组内平方和占总方差的比例（同一份特征、同一个起心种子）。"""
    total = float(((z - z.mean(0)) ** 2).sum())
    return [1.0] + [round(_kmeans(z, classes, rng)[2] / total, 4) for classes in range(2, upto + 1)]


def knee(shares) -> int:
    """组内离散曲线的拐点：离首尾连线最远的那一个类数（类数 1 到 len(shares)）。"""
    y = np.asarray(shares, dtype=np.float64)
    if len(y) < 2:                                   # 只量了类数 1：没有曲线，拐点就是它
        return 1
    x = np.arange(1, len(y) + 1, dtype=np.float64)
    chord = y[0] + (y[-1] - y[0]) * (x - x[0]) / (x[-1] - x[0])
    return int(x[np.argmax(chord - y)])


@dataclass
class Routes:
    """每一副牌表一套聚类：赢了的局按终局痕迹和回合数聚成 classes 类。
    decks 的键是牌表（Samples.route_keys），值是：cards（特征是哪几张卡的词表序号）、mean / std（每一列在这些赢局上的
    均值和标准差：距离在标准化之后的空间里量，「打了几张」和「几个回合」一个尺度）、centres（[classes, 列数]）、
    games（聚了几局）、sizes（每一类几局）、spread（类数 1 到 ROUTE_SPREAD_UP_TO 各自的组内平方和占总方差的比例，
    选类数看的就是它）。类按平均回合数从短到长编号。"""
    classes: int
    decks: dict
    min_share: float = ROUTE_MIN_SHARE
    min_games: int = ROUTE_MIN_GAMES

    @property
    def keys(self) -> list:
        return sorted(self.decks)

    def features(self, s: Samples, games, key) -> np.ndarray:
        """这些局的特征（float [局数, 列数]）：特征卡各打出几张，最后一列是回合数。"""
        games = np.asarray(games, dtype=np.int64)
        return _matrix([s.trace[g] for g in games], s.turns[games], self.decks[key]["cards"])

    def standard(self, s: Samples, games, key) -> np.ndarray:
        """这些局标准化以后的特征：减均值、除标准差（标准差是存盘时的那一份）。"""
        deck = self.decks[key]
        return (self.features(s, games, key) - np.asarray(deck["mean"])) / np.asarray(deck["std"])

    def label(self, s: Samples) -> np.ndarray:
        """每一份记录归哪一类（int16 [G]）：离哪个中心最近。没有聚类的牌表是 -1。"""
        out = np.full(s.games, -1, dtype=np.int16)
        keys = s.route_keys()
        for key in self.keys:
            games = np.nonzero(keys == key)[0]
            if len(games):
                out[games] = _nearest(self.standard(s, games, key), np.asarray(self.decks[key]["centres"]))
        return out

    def representatives(self, vocab, per_class: int = 5) -> dict:
        """每一类拿哪几张卡称呼：牌表 → 类 → {cards: [(卡牌 ID, 这一类的局比这副牌表赢了的局的平均多打出几张), ...],
        turns: 这一类的平均回合数}。只列多打出来的（中心换回张数以后是正的），从多到少。"""
        out = {}
        for key in self.keys:
            deck = self.decks[key]
            std = np.asarray(deck["std"])
            names = []
            for centre in np.asarray(deck["centres"]):
                extra = centre[:-1] * std[:-1]
                top = [j for j in np.argsort(-extra)[:per_class] if extra[j] > 0]
                names.append(dict(cards=[(vocab[deck["cards"][j]], round(float(extra[j]), 2)) for j in top],
                                  turns=round(float(deck["mean"][-1] + centre[-1] * std[-1]), 1)))
            out[key] = names
        return out

    @classmethod
    def fit(cls, s: Samples, games, classes: int, min_share: float = ROUTE_MIN_SHARE, min_games: int = ROUTE_MIN_GAMES,
            seed: int = 0, upto: int = ROUTE_SPREAD_UP_TO) -> Routes:
        """在这些记录（训练那一边赢了的局）上聚：按牌表分开，各自聚成 classes 类；赢了的局不到 min_games 局的牌表不聚。
        特征卡是至少在 min_share 的局里打出过的卡。每一副牌表另记一条组内离散曲线（spread），类数定得对不对看它。"""
        games = np.asarray(games, dtype=np.int64)
        keys = s.route_keys()
        decks = {}
        for key in sorted(set(keys[games].tolist()) - {""}):
            mine = games[keys[games] == key]
            if len(mine) < max(min_games, classes):
                continue
            played = _count(s.trace[mine])
            cards = sorted(card for card, count in played.items() if count >= min_share * len(mine))
            if len(cards) < 2:                      # 小样本：有几张算几张
                cards = sorted(played)
            x = _matrix(s.trace[mine], s.turns[mine], cards)
            mean, std = x.mean(0), np.maximum(x.std(0), 1e-6)
            z = (x - mean) / std
            centres, _, _ = _kmeans(z, classes, np.random.default_rng(seed))
            centres = centres[np.argsort(centres[:, -1])]       # 回合数从短到长编号
            labels = _nearest(z, centres)
            decks[key] = dict(cards=cards, mean=mean.tolist(), std=std.tolist(), centres=centres.tolist(), games=int(len(mine)),
                              sizes=np.bincount(labels, minlength=classes).tolist(), spread=_spread(z, upto, np.random.default_rng(seed)))
        return cls(classes=classes, decks=decks, min_share=min_share, min_games=min_games)

    def extended(self, s: Samples, games, seed: int = 0, upto: int = ROUTE_SPREAD_UP_TO) -> Routes:
        """接着上一轮训时用：已有的牌表留着它的中心（类号的含义不变），还没有的牌表在这些赢局上聚一套。"""
        games = np.asarray(games, dtype=np.int64)
        fresh = np.asarray([g for g in games if s.route_keys()[g] not in self.decks], dtype=np.int64)
        decks = dict(self.decks)
        if len(fresh):
            decks.update(Routes.fit(s, fresh, self.classes, self.min_share, self.min_games, seed, upto).decks)
        return Routes(classes=self.classes, decks=decks, min_share=self.min_share, min_games=self.min_games)

    def to_json(self, vocab) -> dict:
        """存盘的写法：特征卡是卡牌 ID（词表变了也认得），其余照原样。"""
        return dict(classes=self.classes, min_share=self.min_share, min_games=self.min_games,
                    decks={key: {**deck, "cards": [vocab[card] for card in deck["cards"]]} for key, deck in self.decks.items()})

    @classmethod
    def from_json(cls, data: dict, vocab) -> Routes:
        """检查点或 ONNX 元数据里存的聚类读回来：特征卡按卡牌 ID 对回词表序号，新词表里没有的卡那一列恒是 0。"""
        where = {card: index for index, card in enumerate(vocab)}
        decks = {key: {**deck, "cards": [where.get(card, -1) for card in deck["cards"]]} for key, deck in data["decks"].items()}
        return cls(classes=int(data["classes"]), decks=decks, min_share=float(data.get("min_share", ROUTE_MIN_SHARE)),
                   min_games=int(data.get("min_games", ROUTE_MIN_GAMES)))
