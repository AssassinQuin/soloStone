"""读样本文件（格式 solostone-samples/4，写它的是 sim/league/Samples.cs），整理成数组。

文件是小端的。开头：8 个字节 "LSAMPLE4"，每行几个数（int），卡表词表（int 张数，每张一个 .NET BinaryWriter 的串：
7 位编码的长度加 UTF-8），原型词表（int 个数；每个是名字串、职业串、占比万分比 int、卡组画像 52 个 short），
这一个文件的说明（串）。
然后一局接一局：序号、打完了没有、赢家、回合数、记下的决定数、我的原型序号、对方的原型序号、我的牌表的画像
（52 个 short）、8 个每局统计——以上和格式 3 一样；然后是新加的：种子（int）、先手（int，1 或 2）、我的牌表号（串）、
对方的牌表号（串）、终局痕迹（int 对数，每对是卡牌序号 int 加张数 int，按卡牌序号升序，没有是 0 对）、决定数，
再是一个决定接一个决定：52 个字节的头（格式 3 的 48 字节：一局里第几个决定、谁的、第几回合、种类（0 换牌，1 普通）、
答案、阶段、策略当时报的胜率（单精度）、手牌、我的随从、对方的随从、计数、动作各几行；末尾加一个 int：这个决定
往后模拟了几局，没标是 0），然后是这个决定的状态行块：行数 int，行是 44 个字节（卡牌序号 int、第二张卡 int、
原型序号 int、16 个 short），一行的四段在这个决定里按列排——先全部行的卡、全部行的第二卡、全部行的原型、全部的数；
再是动作块：动作数 int，行是 40 个字节（卡牌序号 int、第二张卡 int、16 个 short——动作行没有原型列），
排法和状态行一样按列排（换牌的决定动作数是 0）。尾巴的次序固定：答案是访问次数（-2）的决定先有访问次数
（int 的个数加那几个 int），往后模拟了几局的决定再有四个 int：终结的局数、威胁的局数、崩了的局数、没打完的局数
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
标签作废（label_valid）。
"""
from __future__ import annotations

import struct
from dataclasses import dataclass
from pathlib import Path

import numpy as np

MAGIC = b"LSAMPLE4"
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

# 每个决定开头的 13 个数（行数不在里面；actions 是动作块的行数，rollouts 是这个决定往后模拟的局数）
HEAD = np.dtype([("step", "<i4"), ("seat", "<i4"), ("turn", "<i4"), ("kind", "<i4"), ("label", "<i4"), ("phase", "<i4"),
                 ("value", "<f4"), ("hand", "<i4"), ("mine", "<i4"), ("theirs", "<i4"), ("counts", "<i4"), ("actions", "<i4"),
                 ("rollouts", "<i4")])
DECISIONS = ("label", "phase", "kind", "seat", "turn", "value", "hand", "mine", "theirs", "counts", "actions", "rollouts")
HEAD_BYTES = HEAD.itemsize                  # 52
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


@dataclass
class Samples:
    """几份样本文件合在一起的数组。下标 D 是决定，R 是状态行，RA 是动作行，G 是局。"""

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
    phase: np.ndarray    # int8 [D]
    kind: np.ndarray     # int8 [D]：0 换牌，1 普通
    seat: np.ndarray     # int8 [D]
    turn: np.ndarray     # int16 [D]
    value: np.ndarray    # float32 [D]：策略当时报的胜率；没报（退回了贪心）是 nan
    visits: np.ndarray   # object [D]：答案是访问次数时的那串数（int32 数组），其他答案 None
    roll_k: np.ndarray   # int32 [D]：这个决定往后模拟了几局，没标是 0
    roll_finish: np.ndarray  # int32 [D]：往后模拟里终结的局数
    roll_threat: np.ndarray  # int32 [D]：往后模拟里威胁的局数
    roll_crash: np.ndarray  # int32 [D]：往后模拟里崩了的局数
    roll_unfinished: np.ndarray  # int32 [D]：往后模拟里没打完的局数；「都不是」= roll_k 减这四个
    game: np.ndarray     # int32 [D]：属于第几局
    source: np.ndarray   # int16 [G]：这一局来自第几份文件（给「留出的局只从第一批文件取」用）
    winner: np.ndarray   # int8 [G]
    finished: np.ndarray  # int8 [G]
    turns: np.ndarray    # int16 [G]
    mine_arch: np.ndarray  # int16 [G]：这个座位看的原型（我的）
    their_arch: np.ndarray  # int16 [G]：对方的
    mine_profile: np.ndarray  # int16 [G, 52]：这一局我的牌表的画像
    stats: np.ndarray    # int32 [G, 8]
    seed: np.ndarray     # int32 [G]：这一局的种子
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

    @property
    def decisions(self) -> int:
        return len(self.label)

    @property
    def rows(self) -> int:
        return len(self.card)

    def lengths(self) -> np.ndarray:
        """每个决定有几行状态行。"""
        return np.diff(self.start)

    def action_lengths(self) -> np.ndarray:
        """每个决定有几个动作。"""
        return np.diff(self.astart)

    def row_kinds(self) -> np.ndarray:
        """每一状态行的种类（int8 [R]），由各段的行数推出来，和 Observation.Kind 一样。"""
        lengths = self.lengths()
        position = np.arange(self.rows, dtype=np.int64) - np.repeat(self.start[:-1], lengths)
        hand, mine, theirs, counts = (np.repeat(block, lengths) for block in (self.hand, self.mine, self.theirs, self.counts))
        return row_kinds(position, hand, mine, theirs, counts)

    def outcome(self) -> np.ndarray:
        """每个决定的主角最后赢了没有：1 赢，0 输，没打完或平局是 nan。"""
        won = self.winner[self.game] == self.seat
        lost = (self.winner[self.game] != 0) & ~won
        done = self.finished[self.game] == 1
        out = np.full(self.decisions, np.nan, dtype=np.float32)
        out[done & won] = 1.0
        out[done & lost] = 0.0
        return out

    def label_valid(self) -> np.ndarray:
        """往后模拟的两个标签能不能用来训练（12-16 设计第 3 节）：标过的决定里，崩了的和没打完的合起来不超过一半的才算。"""
        return (self.roll_k > 0) & ((self.roll_crash + self.roll_unfinished) * 2 <= self.roll_k)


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
                    np.where(position < after_hand, 7,
                             np.where(position < after_mine, 8,
                                      np.where(position < after_theirs, 9,
                                               np.where(position < after_activation, ACTIVATION_KIND,
                                                        np.where(position < after_counts, 10, 11)))))).astype(np.int8)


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


def _empty():
    return (np.zeros(0, dtype=HEAD), np.zeros(0, dtype=np.int16), np.zeros(0, dtype=np.int16),
            np.zeros(0, dtype=np.int16), np.zeros((0, WIDTH), dtype=np.int16),
            np.zeros(0, dtype=np.int16), np.zeros(0, dtype=np.int16), np.zeros((0, WIDTH), dtype=np.int16))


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


def _decisions(data, at: int, count: int):
    """一局的决定：头（HEAD 的拷贝）、状态行四列、动作行三列、各决定的访问次数、往后模拟结果、读完以后的位置。
    每个决定是头、状态行块（行数 int 加四列）、动作块（行数 int 加三列：动作行没有原型列）；
    答案是 -2 的决定尾巴上先有访问次数（int 的个数加那几个 int），往后模拟了几局的决定再有四个 int
    （终结、威胁、崩了、没打完；加起来不超过头里的 rollouts）。"""
    if count == 0:
        return (*_empty(), [], [], at)
    heads, cards, seconds, decks, numbers = [], [], [], [], []
    acards, aseconds, anumbers, visits, rolls = [], [], [], [], []
    for _ in range(count):
        head = np.frombuffer(data, dtype=HEAD, count=1, offset=at)[0]
        at += HEAD_BYTES
        hand, mine, theirs, counts = (int(head[key]) for key in ("hand", "mine", "theirs", "counts"))
        expected = FIXED_ROWS + ACTIVATION_ROWS + hand + mine + theirs + counts
        written, at = _int32(data, at)
        if written != expected:
            raise ValueError(f"a decision's state block holds {written} rows, its head says {expected}")
        card, card2, deck, num, at = _rows_block(data, at, written, "state block")
        written, at = _int32(data, at)
        if written != int(head["actions"]):
            raise ValueError(f"a decision's action block holds {written} rows, its head says {int(head['actions'])}")
        acard, acard2, anum, at = _action_block(data, at, written)
        heads.append(head)
        cards.append(card)
        seconds.append(card2)
        decks.append(deck)
        numbers.append(num)
        acards.append(acard)
        aseconds.append(acard2)
        anumbers.append(anum)
        if int(head["label"]) == -2:
            size, at = _int32(data, at)
            visits.append(np.frombuffer(data, dtype="<i4", count=size, offset=at).copy())
            at += size * 4
        else:
            visits.append(None)
        roll = None
        if int(head["rollouts"]) > 0:
            roll = tuple(int(v) for v in np.frombuffer(data, dtype="<i4", count=4, offset=at))
            at += 4 * 4
            if sum(roll) > int(head["rollouts"]):
                raise ValueError(f"a decision's rollout counts sum to {sum(roll)}, more than its {int(head['rollouts'])} rollouts")
        rolls.append(roll)
    return (np.array(heads, dtype=HEAD), np.concatenate(cards), np.concatenate(seconds), np.concatenate(decks),
            np.concatenate(numbers), np.concatenate(acards), np.concatenate(aseconds), np.concatenate(anumbers),
            visits, rolls, at)


def read(path: str | Path, vocab_out: list | None = None, arch_out: dict | None = None, source: int = 0) -> tuple[list, str, dict, dict]:
    """读一份文件：卡表词表、说明、各列、文件尾。文件尾是 run：TRAILER_FIELDS 里那九个数。
    arch_out 拿到原型词表（names/classes/shares/profiles 四个清单，
    profiles 是每条原型的 52 个画像数）。source 是这一份的序号，记在它的每一局上。
    整个文件先读进内存（一份一两百兆）。"""
    path = Path(path)
    data = path.read_bytes()
    columns = dict(card=[], card2=[], deck=[], num=[], acard=[], acard2=[], anum=[], mine_profile=[],
                   game=[], source=[], winner=[], finished=[], turns=[], mine_arch=[], their_arch=[], stats=[], visits=[],
                   rolls=[], seed=[], first=[], my_deck=[], their_deck=[], trace=[],
                   **{key: [] for key in DECISIONS})
    if data[:8] != MAGIC:
        older = {b"LSAMPLE3": "3", b"LSAMPLE2": "2"}.get(bytes(data[:8]))
        tail = f": it holds solostone-samples/{older}, which is no longer read" if older else ""
        raise ValueError(f"{path}: not a solostone-samples/4 file{tail}")
    width, at = _int32(data, 8)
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
    game = 0
    trailer_at = None
    try:
        while at < len(data):
            number, at = _int32(data, at)
            if number == -1:                         # 文件尾的哨兵：最后一局之后
                trailer_at = at
                break
            finished, at = _int32(data, at)
            winner, at = _int32(data, at)
            turns, at = _int32(data, at)
            at += 4                                  # 记下的决定数
            mine_arch, at = _int32(data, at)
            their_arch, at = _int32(data, at)
            mine_profile = np.frombuffer(data, dtype="<i2", count=PROFILE_LEN, offset=at).copy()
            at += PROFILE_LEN * 2
            stats = np.frombuffer(data, dtype="<i4", count=STATS, offset=at).copy()
            at += STATS * 4
            seed, at = _int32(data, at)
            first, at = _int32(data, at)
            mine_deck, at = _string(data, at)
            their_deck, at = _string(data, at)
            pairs, at = _int32(data, at)
            trace, at = _trace(data, at, pairs)
            count, at = _int32(data, at)
            head, cards, seconds, decks, numbers, acards, aseconds, anumbers, visits, rolls, at = _decisions(data, at, count)
            columns["card"].append(cards)
            columns["card2"].append(seconds)
            columns["deck"].append(decks)
            columns["num"].append(numbers)
            columns["acard"].append(acards)
            columns["acard2"].append(aseconds)
            columns["anum"].append(anumbers)
            columns["visits"].append(np.array(visits, dtype=object))
            rolls_box = np.empty(count, dtype=object)
            rolls_box[:] = rolls
            columns["rolls"].append(rolls_box)
            for key in DECISIONS:
                columns[key].append(head[key])
            columns["game"].append(np.full(count, game, dtype=np.int32))
            columns["source"].append(np.array([source], dtype=np.int16))
            columns["winner"].append(np.array([winner], dtype=np.int8))
            columns["finished"].append(np.array([finished], dtype=np.int8))
            columns["turns"].append(np.array([turns], dtype=np.int16))
            columns["mine_arch"].append(np.array([mine_arch], dtype=np.int16))
            columns["their_arch"].append(np.array([their_arch], dtype=np.int16))
            columns["mine_profile"].append(mine_profile[None, :])
            columns["stats"].append(stats[None, :])
            columns["seed"].append(np.array([seed], dtype=np.int32))
            columns["first"].append(np.array([first], dtype=np.int8))
            columns["my_deck"].append(np.array([mine_deck.decode("utf-8")], dtype=object))
            columns["their_deck"].append(np.array([their_deck.decode("utf-8")], dtype=object))
            trace_box = np.empty(1, dtype=object)
            trace_box[0] = trace
            columns["trace"].append(trace_box)
            game += 1
    except (ValueError, struct.error) as error:
        raise ValueError(f"{path}: the games stop at byte {at} of {len(data)} ({error}): the layout is not the one this reader knows,"
                         " or the file is cut") from None
    if trailer_at is None:
        raise ValueError(f"{path}: the file has no trailer; it is cut after {game} game(s)")
    if trailer_at + TRAILER_BYTES > len(data):
        raise ValueError(f"{path}: the file ends inside the trailer: the layout is not the one this reader knows, or the file is cut")
    run = dict(zip(TRAILER_FIELDS, struct.unpack_from("<7i2q", data, trailer_at)))
    if trailer_at + TRAILER_BYTES != len(data):
        raise ValueError(f"{path}: the trailer ends at byte {trailer_at + TRAILER_BYTES} of {len(data)}: the layout is not the one this reader knows")
    if vocab_out is not None and not vocab_out:
        vocab_out.extend(vocab)
    if arch_out is not None and not arch_out:
        arch_out.update(names=names, classes=classes, shares=shares, profiles=profiles)
    return vocab, tag.decode("utf-8"), columns, run


def files_in(directory) -> list[Path]:
    """目录里的样本文件：.ls4、.ls3、.ls2 三种名字都找，按开头的 8 个字节认。
    旧格式的文件在这里就报错：不再读（格式 3 是第 6 步加字段时升走的）。"""
    directory = Path(directory)
    found = sorted({*directory.glob("*.ls4"), *directory.glob("*.ls3"), *directory.glob("*.ls2")})
    good, stale = [], []
    for path in found:
        with path.open("rb") as handle:
            magic = handle.read(8)
        (good if magic == MAGIC else stale).append(path)
    if stale:
        raise ValueError(f"{directory}: {', '.join(path.name for path in stale)} hold solostone-samples/2 or /3, which is no longer read")
    return good


def load(paths, seats=None) -> Samples:
    """读几份文件，合成一个 Samples；每份文件的文件尾按 load 的次序收进 run。seats 给了就只要这几个座位的决定（1、2）。"""
    paths = [paths] if isinstance(paths, (str, Path)) else list(paths)
    if not paths:
        raise ValueError("no sample files")
    vocab: list = []
    arch: dict = {}
    pieces = []
    tags = []
    runs = []
    for source, path in enumerate(paths):
        table, tag, columns, run = read(path, vocab, arch, source)
        if table != vocab:
            raise ValueError(f"{path}: its vocabulary differs from the first file's")
        tags.append(f"{Path(path).name}:{tag}")
        pieces.append(columns)
        runs.append(run)
    # 每个决定的列接成一串；局号在各份文件之间接下去。状态行和动作行各自按局拼好，
    # 每个决定从第几行开始由各段的行数算。
    per = {key: np.concatenate([np.concatenate(piece[key]) for piece in pieces]) for key in DECISIONS}
    visits = np.concatenate([np.concatenate(piece["visits"]) for piece in pieces]) if pieces else np.zeros(0, dtype=object)
    rolls = np.concatenate([np.concatenate(piece["rolls"]) for piece in pieces]) if pieces else np.zeros(0, dtype=object)
    games, offset = [], 0
    for piece in pieces:
        games.append(np.concatenate(piece["game"]) + offset)
        offset += len(piece["winner"])
    game = np.concatenate(games)
    card, card2, deck, num = (flatten([item for piece in pieces for item in piece[key]]) for key in ("card", "card2", "deck", "num"))
    acard, acard2, anum = (flatten([item for piece in pieces for item in piece[key]]) for key in ("acard", "acard2", "anum"))
    state_lengths = sum(per[key].astype(np.int64) for key in ("hand", "mine", "theirs", "counts")) + FIXED_ROWS + ACTIVATION_ROWS
    action_lengths = per["actions"].astype(np.int64)
    start = np.concatenate([[0], np.cumsum(state_lengths)]).astype(np.int64)
    astart = np.concatenate([[0], np.cumsum(action_lengths)]).astype(np.int64)
    if seats:
        keep = np.isin(per["seat"], list(seats))
        if not keep.all():
            rows = np.repeat(keep, state_lengths)
            action_rows = np.repeat(keep, action_lengths)
            card, card2, deck, num = card[rows], card2[rows], deck[rows], num[rows]
            acard, acard2, anum = acard[action_rows], acard2[action_rows], anum[action_rows]
            per = {key: value[keep] for key, value in per.items()}
            visits = visits[keep]
            rolls = rolls[keep]
            game = game[keep]
            start = np.concatenate([[0], np.cumsum(state_lengths[keep])]).astype(np.int64)
            astart = np.concatenate([[0], np.cumsum(action_lengths[keep])]).astype(np.int64)
    # 每个决定的往后模拟结果：rolls 是每决定一个四元组或 None（没标），「都不是」不在文件里，读出来由 roll_k 减出来。
    roll_finish, roll_threat, roll_crash, roll_unfinished = (
        np.array([0 if roll is None else roll[slot] for roll in rolls], dtype=np.int32) for slot in range(4))
    return Samples(
        vocab=vocab, tag="; ".join(tags), card=card, card2=card2, deck=deck, num=num, start=start,
        acard=acard, acard2=acard2, anum=anum, astart=astart,
        hand=per["hand"].astype(np.int16), mine=per["mine"].astype(np.int16), theirs=per["theirs"].astype(np.int16),
        counts=per["counts"].astype(np.int16), actions=per["actions"].astype(np.int16),
        label=per["label"].astype(np.int32), phase=per["phase"].astype(np.int8), kind=per["kind"].astype(np.int8),
        seat=per["seat"].astype(np.int8), turn=per["turn"].astype(np.int16), value=per["value"].astype(np.float32),
        visits=visits,
        roll_k=per["rollouts"].astype(np.int32), roll_finish=roll_finish, roll_threat=roll_threat,
        roll_crash=roll_crash, roll_unfinished=roll_unfinished,
        game=game.astype(np.int32),
        source=np.concatenate([item for piece in pieces for item in piece["source"]]).astype(np.int16),
        winner=np.concatenate([item for piece in pieces for item in piece["winner"]]).astype(np.int8),
        finished=np.concatenate([item for piece in pieces for item in piece["finished"]]).astype(np.int8),
        turns=np.concatenate([item for piece in pieces for item in piece["turns"]]).astype(np.int16),
        mine_arch=np.concatenate([item for piece in pieces for item in piece["mine_arch"]]).astype(np.int16),
        their_arch=np.concatenate([item for piece in pieces for item in piece["their_arch"]]).astype(np.int16),
        mine_profile=np.concatenate([item for piece in pieces for item in piece["mine_profile"]]).astype(np.int16),
        stats=np.concatenate([item for piece in pieces for item in piece["stats"]]).astype(np.int32),
        seed=np.concatenate([item for piece in pieces for item in piece["seed"]]).astype(np.int32),
        first=np.concatenate([item for piece in pieces for item in piece["first"]]).astype(np.int8),
        my_deck=np.concatenate([item for piece in pieces for item in piece["my_deck"]]),
        their_deck=np.concatenate([item for piece in pieces for item in piece["their_deck"]]),
        trace=np.concatenate([item for piece in pieces for item in piece["trace"]]),
        arch_names=list(arch.get("names", [])), arch_classes=list(arch.get("classes", [])), arch_shares=list(arch.get("shares", [])),
        arch_profiles=np.array(arch.get("profiles", []), dtype=np.int16).reshape(-1, PROFILE_LEN),
        run=runs,
    )


def flatten(items: list) -> np.ndarray:
    """很多个小数组接成一个大数组；空列表给一个空的 int16。"""
    return np.concatenate(items) if items else np.zeros(0, dtype=np.int16)
