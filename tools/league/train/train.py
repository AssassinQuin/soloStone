"""训练器的命令行（只读样本文件，不碰引擎）。入口是 tools/train_league.py：

  python -I -B tools/train_league.py fit --samples <目录> --out <前缀> [--heads value|v1|v2] [--init <上一轮.pt>] [--epochs 40]
  python -I -B tools/train_league.py evaluate --models <V.pt> <v1.pt> <v2.pt> --samples <目录> [--out <表.json>]
  python -I -B tools/train_league.py parity --model <前缀.pt> [--dump <模拟器 --dump-model 写的文件>] [--samples <目录>]
  python -I -B tools/train_league.py export --model <检查点.pt> --card-vocab <引擎的卡牌词表> --arch-vocab <引擎的原型词表> --out <前缀>
  python -I -B tools/train_league.py winloss --run <一轮的目录> --seed <起始种子>
  python -I -B tools/train_league.py bench --sizes S,M,L --card-vocab <文件> --arch-vocab <文件> --out <目录> [--device cpu]

fit        七个头一起训（V2 路径第 7 步）。--heads 选头集：value 只有价值（V）、v1 是今天的三个头（价值、策略、换牌）、
           v2 是七个头（再加终结、威胁、路线、信念）。留出按种子切（holdout_mask：一条规则，每个命令都用它，规则写进
           检查点）：同一个种子的所有记录——两个座位、先后手——在同一边。损失是各头的损失按权重相加（DEFAULT_WEIGHTS，
           --weights 改）：价值、终结、威胁、换牌是二分类交叉熵，策略、信念、路线是多分类交叉熵；没有标签的决定不进
           对应那一项。AdamW 3e-4、权重衰减 0.01（两张嵌入表不衰减）、一批 512 个决定、梯度裁剪 1.0；留出的局上价值的
           Brier 连续 --patience 轮不降就停，Brier 最低的那一轮存下来。
           三个网络并排（12-16 第 6 节）：同一份数据、同一种子切分、同一组超参数各训一次（--heads value、v1、v2），
           只回答「辅助头有没有拖累价值头」——evaluate 把它们放进一张表。
           --init 从上一轮的检查点接着训（自博弈每一轮都这样）：检查点按卡牌 ID、原型名对齐，路线的聚类中心也带过来
           （类号的含义不变，新出现的牌表才新聚一套）。
           样本走磁盘缓存（samples.py：第一次见到一份文件清单时流式地建 private/train-run/cache/ 下的一个目录，以后内存映射），
           第 0 轮那样放不进内存的集合也训得动。三个开关都记在检查点的 fit 块里：--prefetch（缺省开）后台线程先把后面两批
           建好送上去，主线程发下一步的核不用等这一步算完（送上去的张量、每一步的损失和当场建的一位不差，有探针）；
           --tf32（缺省开）CUDA 上的矩阵乘用 TF32，损失照旧是单精度（对拍不用它）；--buckets（缺省关）按长度分桶：每 epoch
           把打乱后的决定每 64 批一段，段里按（状态行带、动作行带）稳定排序再切批、换牌的决定撒进每一批、批的次序再打乱，
           补的空行少、一轮快三四成——可是在分片上两种排法都量到更差（2026-12-19，M 档 V2 两个 epoch）：按长短细排的留出
           Brier 0.2097 对 0.2045、吻合 0.791 对 0.818、整手留对 0.295 对 1.000（换牌的挤成几批纯换牌的）；分带的三个种子
           Brier 0.209 到 0.210，对不分桶的 0.202 到 0.206，吻合 0.80 对 0.81 到 0.82。一批里长短相近的决定多来自同一局、
           同一个阶段，梯度的噪声大了。拿速度换质量要显式开它。
           写三个文件：<前缀>.pt（检查点：张量、卡牌 ID、原型名、路线聚类、切分规则、训练记录）、<前缀>.onnx
           （给模拟器的评估器，词表和路线类数写在元数据里；只有头集里的头的输出）、<前缀>.json（这些数字）。
evaluate   评估表（12-16 第 6 节、12-17 第 7 节），全部在留出的种子上：固定胜率基线、Brier 和对数损失按阶段和对方
           原型、校准十档、终结和威胁的 AUC 加只看伤害的对照、路线准确率和每一类的代表卡、信念的首选命中率和锁定、
           12-16 第 8 节五条验收线各自的过没过。--models 给几个模型就并排几列。
parity    torch 对 onnxruntime：一批随机输入；给了 --samples 再加一批真实决定；给了 --dump 再和模拟器算出来的逐个决定比。
export    把检查点对齐到引擎现在的词表（export_aligned）：训练在样本自己的词表上，可引擎的词表换了（别名并成一张卡、添了
          新卡）以后模拟器装不下按样本词表导出的 ONNX。按卡牌 ID、原型名对齐后写 <前缀>.onnx（元数据里的 card_vocab /
          arch_vocab 就是那两个文件的内容）、<前缀>.pt（对齐后的检查点：parity、evaluate、下一轮的 --init 直接读）和
          <前缀>.json（带过来、新来、丢掉各多少，新来的和丢掉的 ID 都列出来）。fit 结束时提醒这一步。
winloss   这一轮里野猪术的每一局是怎么赢、怎么输的，按对手的原型分开数（winloss.py）。
bench     每档规模一个未训练的模型导出 ONNX，onnxruntime 量一次推理的耗时。不读样本文件。

答案里的下标是合法清单里的下标，也就是动作块里的第几个动作：logits 与动作张量一一对齐，打分和交叉熵都直接按这个
下标 gather。标签列（答案、输赢、往后模拟、原型、路线类）都不在模型的输入张量里：输入只有 model.INPUTS 那 13 个名字。
torch 和 onnxruntime 不在系统 Python 里，用训练用的虚拟环境。
"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import argparse
import importlib.util
import json
import math
import os
import queue
import sys
import threading
import time
from collections import defaultdict
from fractions import Fraction
from pathlib import Path

import numpy as np
import torch
import torch.nn.functional as F

try:
    # 官方进度条（负责人 2026-12-20：训练日志用 tqdm 这类官方进度条，不手搓）。disable=False 常开：
    # 终端上是真进度条，重定向进日志文件时 tqdm 自己降级成定期的进度行——日志里也看得到训练在走。
    from tqdm import tqdm
except ImportError:  # requirements 里有 tqdm；没有它的环境退化为直通，不画条。
    class tqdm:  # noqa: SameName
        def __init__(self, iterable, **kwargs):
            self.it = iterable
        def __iter__(self):
            return iter(self.it)
        def set_postfix_str(self, *args, **kwargs):
            pass
        def close(self):
            pass
        def __enter__(self):
            return self
        def __exit__(self, *args):
            pass

from . import samples as S
from . import winloss
from . import model as M
from .model import INPUTS, HAND_ROWS, HEAD_OUTPUTS, HEAD_SETS, Net, export

STATE_ROWS = S.MAX_ROWS          # Observation.MaxRows：状态行补空到这个数
ACTION_ROWS = S.MAX_ACTIONS      # Observation.MaxActions：动作行补空到这个数
if (M.STATE_ROWS, M.ACTION_ROWS, M.HAND_OFFSET, M.DECK_SLOTS, M.CANDIDATE_START) != \
        (STATE_ROWS, ACTION_ROWS, S.FIXED_ROWS, 9, S.CANDIDATE_START):
    raise RuntimeError("model.py and samples.py disagree on the row layout")
if (S.FIXED_KINDS[1], S.FIXED_KINDS[2], S.FIXED_KINDS[3], S.FIXED_KINDS[5], S.FIXED_KINDS[6], S.FIXED_KINDS[8]) != \
        (S.MY_RESOURCE_KIND, S.THEIR_RESOURCE_KIND, 1, 3, 4, 6):
    raise RuntimeError("the damage control reads fixed rows 1, 2, 3, 5, 6, 8 by kind; Observation.FixedRows changed")
MY_RESOURCE, THEIR_RESOURCE, MY_HERO, MY_WEAPON, THEIR_HERO, THEIR_WEAPON = 1, 2, 3, 5, 6, 8   # 固定块里的行号
PHASES = {2: "ordinary", 3: "discard", 4: "feed", 5: "setup", 6: "loop"}
HEADS = ("value", "policy", "keep", "belief", "win_now", "lose_soon", "route")
DEFAULT_WEIGHTS = {"value": 1.0, "policy": 1.0, "keep": 1.0, "belief": 0.5, "win_now": 0.3, "lose_soon": 0.3, "route": 0.3}
HOLDOUT_FRACTION = 0.1           # 留出多少（按种子）
STAGES = ("mulligan", "turns 1-4", "turns 5-8", "turn 9+")   # 阶段：换牌，然后按对局计数器的回合分三段
FEW = 200                        # 一组（一档）的局数不到这个数就不下结论，表里标出来
BASE_MIN_GAMES = 20              # 固定胜率基线：一组里训练的局不到这个数就退到粗一层的组
NAMES_FILE = Path(__file__).resolve().parents[3] / "facts" / "league" / "source" / "cards.zh.json"
BUCKET_BATCHES = 64               # 按长度分桶：每这么多批的决定为一段
BUCKET_ROWS = 8                   # 状态行每这么多行一条带（带内保持随机次序）；动作行按 2 的幂分带
TRIM_BATCHES = 256                # 内存映射的样本：每这么多批把行表的页从进程的工作集里放出去一次
LABEL_CHUNK = 128_000             # 标签和见过的卡按这么多决定一段地读行表，读完一段放一次页
PREFETCH_DEPTH = 2                # 预取：队列里最多攒几批


# ---- 留出的切分 -----------------------------------------------------------------------------

def split_rule(fraction: float) -> tuple[int, int]:
    """留出比例写成最简分数 N/D：种子 mod D 小于 N 的局留出。0.1 是 (10, 1)：种子个位是 0 的局。"""
    ratio = Fraction(fraction).limit_denominator(100)
    if ratio <= 0 or ratio >= 1:
        raise ValueError(f"the holdout fraction must be between 0 and 1, got {fraction}")
    return ratio.denominator, ratio.numerator


def holdout_mask(seeds, mod: int, below: int) -> np.ndarray:
    """留出的规则，只此一处（fit 写进检查点，evaluate、parity 从检查点读回来）：种子 mod mod 小于 below 的局留出。
    同一个种子的所有记录——两个座位、先后手——种子相同，所以在同一边。"""
    return (np.asarray(seeds, dtype=np.int64) % mod) < below


# ---- 标签 -----------------------------------------------------------------------------------

class Targets:
    """每个决定各个头的标签和「有没有标签」（numpy，[决定]）。标签不进输入张量。"""

    def __init__(self, s: S.Samples, routes: S.Routes | None = None):
        self.outcome = np.nan_to_num(s.outcome(), nan=0.0).astype(np.float32)     # 1 赢 0 输 0.5 平局；没打完的没有标签
        self.has_outcome = np.isfinite(s.outcome())
        valid = s.label_valid()
        self.win_now = np.where(valid, s.roll_finish / np.maximum(s.roll_k, 1), 0.0).astype(np.float32)
        self.lose_soon = np.where(valid, s.roll_threat / np.maximum(s.roll_k, 1), 0.0).astype(np.float32)
        self.has_roll = valid
        # 路线只在赢了的局上训练；牌表没有聚类的局没有标签。
        classes = routes.label(s) if routes is not None else np.full(s.games, -1, dtype=np.int16)
        self.route_class = classes[s.game].astype(np.int64)   # 每个决定：它那一局的类号
        self.has_route = (s.won() & (classes >= 0))[s.game]
        # 信念：对方的原型在候选 8 行里是第几行（没有候选行带着它就没有标签）。候选行在状态行表里，一段一段地取、取完一段
        # 把页放出去：整份的表有几 GB，一次全取工作集一下涨到 4.4 GB（2026-12-19 在第 0 轮上量的）。
        fixed = np.arange(S.CANDIDATE_START, S.CANDIDATE_START + 8)
        candidate = np.empty((s.decisions, 8), dtype=np.int64)
        for lo in range(0, s.decisions, LABEL_CHUNK):
            hi = min(lo + LABEL_CHUNK, s.decisions)
            candidate[lo:hi] = s.deck[np.minimum(s.start[lo:hi, None] + fixed[None, :], s.rows - 1)]
            s.release()
        candidate[fixed[None, :] >= s.lengths()[:, None]] = -1
        hit = (candidate >= 0) & (candidate == s.their_arch[s.game][:, None])
        self.belief_row = hit.argmax(1).astype(np.int64)
        self.has_belief = hit.any(1)
        self.candidate = candidate                            # [决定, 8]：评估表按它把首选的行换回原型

    def take(self, idx: np.ndarray) -> dict:
        """一批决定的标签（torch，float / bool / long）。"""
        return {name: torch.from_numpy(np.asarray(getattr(self, name)[idx])) for name in (
            "outcome", "has_outcome", "win_now", "lose_soon", "has_roll", "route_class", "has_route", "belief_row", "has_belief")}


def targets(s: S.Samples, routes: S.Routes | None = None) -> Targets:
    return Targets(s, routes)


# ---- 一批决定 -------------------------------------------------------------------------------

def _take(source: np.ndarray, start: np.ndarray, length: np.ndarray, limit: int, fill) -> np.ndarray:
    """按决定取行：source 是 [行] 或 [行, 宽]；start [批] 是每个决定的行从第几行起、length [批] 是几行。
    回 [批, limit] 或 [批, limit, 宽]：超出自己行数的位置补 fill。一次 numpy，不逐个决定循环。"""
    position = np.arange(limit)
    inside = position[None, :] < length[:, None]
    index = start[:, None] + np.minimum(position[None, :], np.maximum(length[:, None] - 1, 0))
    out = source[index]
    out[~inside] = fill
    return out


def _to_device(host: torch.Tensor, device: torch.device, pinned: list) -> torch.Tensor:
    """主机上的张量送到设备上。设备是 CUDA 时先拷进一块锁页内存，再不阻塞地拷过去——从可以换出的内存拷是同步的，会把发出
    拷贝的线程卡到拷完，后台线程的预取就叠不到 GPU 正在算的那一批上。锁页的那一块记在 pinned 里，这一批还在它就在
    （拷贝没完成以前不能放）。设备是 CPU 就原样送。"""
    if device.type != "cuda":
        return host.to(device)
    pin = torch.empty(host.shape, dtype=host.dtype, pin_memory=True)
    pin.copy_(host)
    pinned.append(pin)
    return pin.to(device, non_blocking=True)


class Batch:
    """一批决定：状态行、动作行各自补到这一批里最多的行数（不超过 STATE_ROWS / ACTION_ROWS），卡组画像 9 份，已经送到设备上。
    训练和打分只送到那么长：补满 171 / 512 比这慢四倍、显存多两倍（M 档一批 512 个决定：657 毫秒、6.97 GiB 对 150 毫秒、
    2.4 GiB），而算出来的数一模一样——补的空行在注意力里本来就是被掩掉的。导出的 ONNX 和对拍照旧是满形状（C# 那边补满）。
    logits 与动作张量一一对齐，答案（合法清单里的下标）就是动作块里的下标；
    action_mask 就是动作段的 is_action，策略的损失在它上面对不上就掩掉。valid 照模拟器的摆法：
    候选行没有原型（deck 是 -1）时也是 0，网络不读那一行。t（Targets）不给就不带路线标签。
    输入张量只有 model.INPUTS 那 13 个名字（self.tensors）；标签挂在批次对象上。"""

    def __init__(self, s: S.Samples, kinds: np.ndarray, idx, device, t: Targets | None = None, trim: bool = True):
        t = t if t is not None else targets(s)
        device = torch.device(device)
        idx = np.asarray(idx, dtype=np.int64)
        # 每个决定几行：只看这一批的（lengths() 是全表的差分，每批算一遍全表是白算）。
        state, actions = s.start[idx + 1] - s.start[idx], s.astart[idx + 1] - s.astart[idx]
        # 状态行至少要有固定 18 行加手牌 10 行（换牌头读手牌那 10 行）；动作行至少 1 行。trim 为假时补满（对拍 ONNX 要满形状）。
        rows = int(min(STATE_ROWS, max(S.FIXED_ROWS + HAND_ROWS, int(state.max()) if len(state) else 0))) if trim else STATE_ROWS
        acts = int(min(ACTION_ROWS, max(1, int(actions.max()) if len(actions) else 0))) if trim else ACTION_ROWS
        self.rows, self.acts = rows, acts
        start, astart = s.start[idx], s.astart[idx]
        card = _take(s.card, start, state, rows, -1)
        card2 = _take(s.card2, start, state, rows, -1)
        deck = _take(s.deck, start, state, rows, -1)
        num = _take(s.num, start, state, rows, 0)
        kind = _take(kinds, start, state, rows, 0)
        valid = (np.arange(rows)[None, :] < state[:, None]).astype(np.float32)
        valid[(kind == S.CANDIDATE_KIND) & (deck < 0)] = 0
        a_card = _take(s.acard, astart, actions, acts, -1)
        a_card2 = _take(s.acard2, astart, actions, acts, -1)
        a_num = _take(s.anum, astart, actions, acts, 0)
        action = (np.arange(acts)[None, :] < actions[:, None]).astype(np.float32)
        # 卡组画像：第 0 份是我的牌表（永远有效），1–8 份按候选行次序取候选行的原型的画像；不是候选的行全 0、无效。
        mine = s.mine_profile[s.game[idx]].astype(np.float32)
        candidate = deck[:, S.CANDIDATE_START:S.CANDIDATE_START + 8]
        has = (candidate >= 0)[:, :, None]
        if len(s.arch_profiles):
            profiles = s.arch_profiles[np.clip(candidate, 0, len(s.arch_profiles) - 1)].astype(np.float32) * has
        else:
            profiles = np.zeros((len(idx), 8, S.PROFILE_LEN), dtype=np.float32)
        deck_num = np.concatenate([mine[:, None, :], profiles], axis=1)
        deck_valid = np.concatenate([np.ones((len(idx), 1), dtype=np.float32), has[:, :, 0].astype(np.float32)], axis=1)
        self.tensors = {
            "card": card.astype(np.int64), "card2": card2.astype(np.int64), "deck": deck.astype(np.int64),
            "num": num.astype(np.float32), "kind": kind.astype(np.int64), "valid": valid,
            "a_card": a_card.astype(np.int64), "a_card2": a_card2.astype(np.int64), "a_num": a_num.astype(np.float32),
            "a_valid": action.copy(), "is_action": action, "deck_num": deck_num, "deck_valid": deck_valid}
        self.pinned = []                                                # 锁页的中转内存（_to_device）
        self.tensors = dict(zip(self.tensors, (_to_device(torch.from_numpy(value), device, self.pinned)
                                                for value in self.tensors.values())))
        self.idx = idx
        self.label = _to_device(torch.from_numpy(s.label[idx].astype(np.int64)), device, self.pinned)
        self.phase = _to_device(torch.from_numpy(s.phase[idx].astype(np.int64)), device, self.pinned)
        self.mulligan = _to_device(torch.from_numpy((s.kind[idx] == 0).astype(np.float32)), device, self.pinned)
        self.hand = _to_device(torch.from_numpy(s.hand[idx].astype(np.int64)), device, self.pinned)
        for key, value in t.take(idx).items():
            setattr(self, {"route_class": "route", "belief_row": "belief"}.get(key, key), _to_device(value, device, self.pinned))
        self.action_mask = self.tensors["is_action"]
        # 答案是访问次数的决定（-2）：目标分布是归一后的访问次数，和合法清单同序。
        counted = np.nonzero(s.label[idx] == -2)[0]
        self.visit_target = None
        if len(counted):
            dense = np.zeros((len(idx), acts), dtype=np.float32)
            for row in counted:
                visits = np.asarray(s.visits[idx[row]], dtype=np.float64)
                dense[row, :min(len(visits), acts)] = visits[:acts] / max(visits.sum(), 1.0)
            self.visit_target = _to_device(torch.from_numpy(dense), device, self.pinned)


def bucketed(order, lengths, action_lengths, size: int) -> list:
    """按长度分桶的一个 epoch 的批次（下标数组，次序还没打乱）。order 是打乱过的决定，每 BUCKET_BATCHES × size 个为一段，段里：
    换牌的决定（动作行数 0）按段里的整批数均分，每批 k 个、前几批多一个——换牌头每一步都有梯度，和不分桶时一样（挨着排序
    它们会挤成几批纯换牌的，一轮只有几步在训换牌头：2026-12-19 在分片上量到整手留对 1.000 掉到 0.295）；
    其余的决定按（状态行带、动作行带）稳定排序，状态行每 BUCKET_ROWS 行一条带、动作行按 2 的幂——同一条带里保持进来的随机
    次序，一批是这条带里随机的一份；按长短细排再切的话一批里多是同一局挨着的决定（纯一批一种动作数的决定也不利于各个头：
    同一次量到留出的 Brier 0.2045 变 0.2097、吻合 0.818 变 0.791）。再切成连续的一批、每批补到 size 个。每段剩下的那几个并进
    下一段，所以一轮下来只有最后一批可能不满，一批的数目和不分桶一样，每个决定恰好在一批里。"""
    order = np.asarray(order, dtype=np.int64)
    out, carry, chunk = [], order[:0], max(1, BUCKET_BATCHES) * size
    for at in range(0, len(order), chunk):
        pool = np.concatenate([carry, order[at:at + chunk]])
        counted = action_lengths[pool] > 0
        plain, mulligan = pool[counted], pool[~counted]
        band = (np.maximum(lengths[plain], S.FIXED_ROWS + HAND_ROWS) - S.FIXED_ROWS - HAND_ROWS) // BUCKET_ROWS
        key = band * 64 + np.floor(np.log2(action_lengths[plain])).astype(np.int64)
        plain = plain[np.argsort(key, kind="stable")]
        whole = len(pool) // size
        if whole:
            share = min(size, len(mulligan) // whole)                      # 每批几个换牌的
            counts = share + (np.arange(whole) < min(size - share, len(mulligan) - share * whole))   # 前 extra 批多一个
            bounds = np.concatenate([[0], np.cumsum(size - counts)])
            spread = np.concatenate([[0], np.cumsum(counts)])
            out += [np.concatenate([plain[bounds[i]:bounds[i + 1]], mulligan[spread[i]:spread[i + 1]]]) for i in range(whole)]
            carry = np.concatenate([plain[bounds[-1]:], mulligan[spread[-1]:]])
        else:
            carry = pool
    if len(carry):
        out.append(carry)
    return out


def batch_indices(order, lengths, action_lengths, size: int, bucket: bool = True, seed=None):
    """iterate 的批次下标。bucket 为假：把 order 切成连续的 size 个（最后一批可能不满）——一直以来的做法。为真：
    bucketed 的批次再打乱次序（seed 给了才打乱；fit 传 [种子, 轮数]）。"""
    order = np.asarray(order, dtype=np.int64)
    if not bucket:
        for at in range(0, len(order), size):
            yield order[at:at + size]
        return
    parts = bucketed(order, lengths, action_lengths, size)
    if seed is not None and len(parts) > 1:
        parts = [parts[i] for i in np.random.default_rng(list(seed) if hasattr(seed, "__iter__") else seed).permutation(len(parts))]
    yield from parts


def iterate(s: S.Samples, kinds: np.ndarray, idx, batch: int, device, t: Targets | None = None, trim: bool = True,
            bucket: bool = False, seed=None):
    """一批一批地出 Batch：idx 的次序（fit 给的是打乱过的）切成 batch 个一批，bucket 为真按长度分桶（batch_indices）。
    内存映射来的样本每 TRIM_BATCHES 批把行表的页从工作集里放出去一次（Samples.release），第一批之前也放一次：
    加载、算标签时碰过的页不带进训练里。"""
    idx = np.asarray(idx, dtype=np.int64)
    lengths, action_lengths = s.start[1:] - s.start[:-1], s.astart[1:] - s.astart[:-1]
    for count, part in enumerate(batch_indices(idx, lengths, action_lengths, batch, bucket, seed), 1):
        if count == 1 or (count - 1) % TRIM_BATCHES == 0:
            s.release()
        yield Batch(s, kinds, part, device, t, trim)


def prefetch(batches, device, depth: int = 2):
    """后台线程先建后面几批（行从内存映射里取、送到设备上），队列里最多 depth 批：主线程算第 i 批时它在建第 i+1 批，
    读文件的时间和 GPU 的时间叠在一起。depth 是 0 就不开线程，一批接一批当场建。线程里出的错在主线程原样再抛一遍。"""
    if depth <= 0:
        yield from batches
        return
    line, closed = queue.Queue(maxsize=depth), threading.Event()

    def run() -> None:
        try:
            for batch in batches:
                while not closed.is_set():
                    try:
                        line.put(batch, timeout=0.5)
                        break
                    except queue.Full:
                        continue
                if closed.is_set():
                    return
            line.put(None)
        except BaseException as error:                 # noqa: BLE001 — 交给主线程
            line.put(error)

    threading.Thread(target=run, name="batch-prefetch", daemon=True).start()
    try:
        while True:
            item = line.get()
            if item is None:
                return
            if isinstance(item, BaseException):
                raise item
            yield item
    finally:
        closed.set()


def usable(s: S.Samples) -> np.ndarray:
    """能进网络的决定：状态行不超过 STATE_ROWS、动作不超过 ACTION_ROWS；换牌的都行，其余的至少要有一个动作。"""
    return np.nonzero((s.lengths() <= STATE_ROWS) & (s.action_lengths() <= ACTION_ROWS)
                      & ((s.kind == 0) | (s.actions > 0)))[0]


def training_cards(s: S.Samples, idx: np.ndarray) -> torch.Tensor:
    """要学的那几个决定的行上出现过的卡（状态行的 card/card2 和动作行的 acard/acard2）：
    模型见过哪些卡，只按要学的决定算，留出的局不算。一段决定一段决定地取，取完一段把内存映射的页放出去（整份的状态行表
    有几 GB，一次全取工作集跟着涨到 4 GB）；结果和一次全取一样。"""
    chosen = np.zeros(s.decisions, dtype=bool)
    chosen[idx] = True
    lengths, action_lengths = s.lengths(), s.action_lengths()
    seen = []
    for lo in range(0, s.decisions, LABEL_CHUNK):
        hi = min(lo + LABEL_CHUNK, s.decisions)
        if not chosen[lo:hi].any():
            continue
        rows, arows = np.repeat(chosen[lo:hi], lengths[lo:hi]), np.repeat(chosen[lo:hi], action_lengths[lo:hi])
        state, action = slice(int(s.start[lo]), int(s.start[hi])), slice(int(s.astart[lo]), int(s.astart[hi]))
        part = np.concatenate([s.card[state][rows], s.card2[state][rows], s.acard[action][arows], s.acard2[action][arows]])
        seen.append(np.unique(part.astype(np.int64)))
        s.release()
    cards = np.unique(np.concatenate(seen)) if seen else np.empty(0, dtype=np.int64)
    return torch.from_numpy(cards)


# ---- 损失、打分 -----------------------------------------------------------------------------

def _masked_mean(values: torch.Tensor, mask: torch.Tensor) -> torch.Tensor:
    return (values * mask).sum() / mask.sum().clamp(min=1)


def loss_of(model: Net, batch: Batch, weights: dict, numbers: bool = True) -> tuple[torch.Tensor, dict]:
    """各头的损失按权重相加。没有标签的决定不进对应那一项（掩码乘掉、分母只数有标签的）。
    模型的头集里没有的头、权重是 0 的头都不算。回（总损失，各头没乘权重的损失）。numbers 为假时各头的损失回张量
    （已经 detach），调用方晚一点再读——fit 预取时这么用，主线程不用等这一步算完就能排下一步的核。"""
    out = dict(zip(model.output_names, model(**batch.tensors)))
    losses = {}
    if "value" in out and weights.get("value", 0) > 0:
        losses["value"] = _masked_mean(F.binary_cross_entropy(out["value"], batch.outcome, reduction="none"), batch.has_outcome.float())
    if "logits" in out and weights.get("policy", 0) > 0:
        plain = ((batch.label >= 0) & (batch.mulligan == 0)).float()
        counted = (batch.label == -2).float()
        scores = F.log_softmax(out["logits"].masked_fill(batch.action_mask == 0, -1.0e9), dim=1)
        # 答案就是动作块里的下标。换牌的答案是留牌的位掩码、没有答案的是 -1：都不进这一项，它们取下标 0 只为 gather 不越界
        # （一批的动作列只补到这一批最多的动作数，位掩码可以比它大）。
        index = torch.where(plain > 0, batch.label, torch.zeros_like(batch.label))
        picked = scores.gather(1, index.unsqueeze(1)).squeeze(1)
        total = -(picked * plain)
        if batch.visit_target is not None:
            total = total - (scores * batch.visit_target).sum(1)
        losses["policy"] = total.sum() / (plain + counted).sum().clamp(min=1)
    if "keep" in out and weights.get("keep", 0) > 0:
        rows = torch.arange(HAND_ROWS, device=batch.hand.device)
        in_hand = (rows[None, :] < batch.hand[:, None]).float()
        target = ((batch.label[:, None] >> rows[None, :]) & 1).float() * in_hand
        mask = in_hand * batch.mulligan[:, None] * (batch.label[:, None] >= 0).float()
        losses["keep"] = _masked_mean(F.binary_cross_entropy_with_logits(out["keep"], target, reduction="none"), mask)
    if "belief" in out and weights.get("belief", 0) > 0:
        # belief 回的是概率（合法候选行上的 softmax）：交叉熵就是目标那一行的概率取负对数。
        picked = out["belief"].gather(1, batch.belief[:, None]).squeeze(1)
        losses["belief"] = _masked_mean(-torch.log(picked.clamp(min=1e-8)), batch.has_belief.float())
    for name in ("win_now", "lose_soon"):
        if name in out and weights.get(name, 0) > 0:
            losses[name] = _masked_mean(F.binary_cross_entropy(out[name], getattr(batch, name), reduction="none"), batch.has_roll.float())
    if "route" in out and weights.get("route", 0) > 0:
        # 没有标签的行类号是 -1（输了的局、没聚类的牌表）：夹到 0，它们被掩码乘掉，不进损失。
        losses["route"] = _masked_mean(F.cross_entropy(out["route"], batch.route.clamp(min=0), reduction="none"), batch.has_route.float())
    total = sum(weights[name] * value for name, value in losses.items())
    each = {name: value.detach() for name, value in losses.items()}
    return total, ({name: float(value) for name, value in each.items()} if numbers else each)


@torch.no_grad()
def predict(model: Net, s: S.Samples, kinds: np.ndarray, idx, device, batch: int = 512, t: Targets | None = None) -> dict:
    """模型在这些决定上的每个输出（numpy，按 output_names 拼起来）。"""
    model.eval()
    out = defaultdict(list)
    for part in prefetch(iterate(s, kinds, idx, batch, device, t), device):
        for name, value in zip(model.output_names, model(**part.tensors)):
            out[name].append(value.float().cpu().numpy())
    result = {}
    for name, parts in out.items():
        if parts[0].ndim == 2 and len({part.shape[1] for part in parts}) > 1:
            # 每批的动作数不一样多（只补到这一批最多的动作）：接起来时补到最宽的，补的位置是 -1e9，和模型给不是动作的位置一样。
            result[name] = np.full((sum(len(part) for part in parts), max(part.shape[1] for part in parts)), -1.0e9, dtype=parts[0].dtype)
            at = 0
            for part in parts:
                result[name][at:at + len(part), :part.shape[1]] = part
                at += len(part)
        else:
            result[name] = np.concatenate(parts)
    return result


def log_loss(prediction, outcome) -> float:
    prediction = np.clip(np.asarray(prediction, dtype=np.float64), 1e-6, 1 - 1e-6)
    outcome = np.asarray(outcome, dtype=np.float64)
    return float(-(outcome * np.log(prediction) + (1 - outcome) * np.log(1 - prediction)).mean())


def agreement_rows(logits, s: S.Samples, idx, mask) -> dict:
    """策略在一个子集上的吻合率：逐个决定比网络挑的和老师标的是不是同一个动作。"""
    chosen = np.asarray(mask, dtype=bool)
    if not chosen.any():
        return {"agreement": float("nan"), "decisions": 0}
    picked = logits[chosen].argmax(1)
    return {"agreement": float((picked == s.label[idx][chosen]).mean()), "decisions": int(chosen.sum())}


def mulligan_row(keep, s: S.Samples, idx, mask) -> dict:
    """换牌：整手留对的比例和每一张留对的比例。"""
    chosen = np.asarray(mask, dtype=bool)
    if not chosen.any():
        return {"exact": float("nan"), "per card": float("nan"), "decisions": 0}
    rows = np.arange(HAND_ROWS)
    in_hand = rows[None, :] < s.hand[idx][chosen][:, None]
    truth = ((s.label[idx][chosen][:, None] >> rows[None, :]) & 1).astype(bool)
    same = (keep[chosen] > 0) == truth
    return {"exact": float((same | ~in_hand).all(1).mean()), "per card": float(same[in_hand].mean()) if in_hand.any() else float("nan"),
            "decisions": int(chosen.sum())}


@torch.no_grad()
def score(model: Net, s: S.Samples, kinds: np.ndarray, idx, device, batch: int = 512, t: Targets | None = None) -> dict:
    """留出（或训练）决定上的读数，每一轮末打一行、早停看的就是它的 brier：
    Brier 和对数损失、吻合率（总体、分阶段）、换牌整手留对的比例、辅助头的读数（有那个头才出）。"""
    t = t if t is not None else targets(s)
    idx = np.asarray(idx, dtype=np.int64)
    p = predict(model, s, kinds, idx, device, batch, t)
    out = {}
    if "value" in p:
        known = t.has_outcome[idx]
        out["brier"] = float(((p["value"][known] - t.outcome[idx][known]) ** 2).mean()) if known.any() else float("nan")
        out["log loss"] = log_loss(p["value"][known], t.outcome[idx][known]) if known.any() else float("nan")
    if "logits" in p:
        plain = (s.label[idx] >= 0) & ~is_mulligan(s, idx)          # 普通决定（不是换牌）才比动作
        out.update(agreement_rows(p["logits"], s, idx, plain))
        for phase, name in PHASES.items():
            out[name] = agreement_rows(p["logits"], s, idx, plain & (s.phase[idx] == phase))
    if "keep" in p:
        out["mulligan"] = mulligan_row(p["keep"], s, idx, (s.label[idx] >= 0) & is_mulligan(s, idx))
    for name in ("win_now", "lose_soon"):
        if name in p:
            has = t.has_roll[idx]
            out[name] = {"brier": float(((p[name][has] - getattr(t, name)[idx][has]) ** 2).mean()) if has.any() else float("nan"),
                         "decisions": int(has.sum())}
    if "route" in p:
        has = t.has_route[idx]
        out["route"] = {"accuracy": float((p["route"][has].argmax(1) == t.route_class[idx][has]).mean()) if has.any() else float("nan"),
                        "decisions": int(has.sum())}
    if "belief" in p:
        has = t.has_belief[idx]
        out["belief"] = {"top-1": float((p["belief"][has].argmax(1) == t.belief_row[idx][has]).mean()) if has.any() else float("nan"),
                         "decisions": int(has.sum())}
    return out


def brief(result: dict) -> str:
    """每一轮末那一行的留出读数。"""
    parts = [f"brier {result['brier']:.4f}" if "brier" in result else "no value head"]
    if "agreement" in result:
        parts.append(f"agreement {result['agreement']:.3f}")
    if "mulligan" in result:
        parts.append(f"mulligan exact {result['mulligan']['exact']:.3f}")
    for name in ("win_now", "lose_soon"):
        if name in result:
            parts.append(f"{name} brier {result[name]['brier']:.3f}")
    if "belief" in result:
        parts.append(f"belief top-1 {result['belief']['top-1']:.3f}")
    if "route" in result:
        parts.append(f"route {result['route']['accuracy']:.3f}")
    return ", ".join(parts)


# ---- 每局的线统计 ---------------------------------------------------------------------------

def seat_games(s: S.Samples, seat: int) -> np.ndarray:
    """这个座位做过决定的局。"""
    return np.unique(s.game[s.seat == seat])


def line_stats(s: S.Samples, games, seat: int) -> dict:
    """一个座位在一些局里的线统计：恩佐斯上过场、出过剑的局各占多少，平均激活几次，第一次激活在第几回合。"""
    games = np.asarray(games, dtype=np.int64)
    if len(games) == 0:
        return {"games": 0}
    stats = s.stats[games]
    finished = s.finished[games] == 1
    mine = np.isin(s.game, games) & (s.seat == seat)
    # 策略报过胜率的（网络策略）才量：它只在退回时不报。
    fallback = float(np.isnan(s.value[mine]).mean()) if np.isfinite(s.value[mine]).any() else None
    return {
        "games": int(len(games)),
        "finished": int(finished.sum()),
        "won": float((s.winner[games][finished] == seat).mean()) if finished.any() else float("nan"),
        "BE_017 on the board": float((stats[:, 3] == 1).mean()),
        "saw the sword": float((stats[:, 2] == 1).mean()),
        "activations per game": float(stats[:, 0].mean()),
        "first activation turn (games that activated)": float(stats[:, 4][stats[:, 4] > 0].mean()) if (stats[:, 4] > 0).any() else float("nan"),
        "discarded BE_017": float((stats[:, 6] == 1).mean()),
        "fell back": fallback,
    }


def owner_sources(tag: str) -> list[int]:
    """tag 带 owner-replay 的文件（负责人真实对局转出来的样本）在 load 顺序里的序号；没有就空表。"""
    return [i for i, part in enumerate(tag.split("; ")) if "owner-replay" in part]


# ---- 检查点 ---------------------------------------------------------------------------------

def save_model(model: Net, path, card_ids, arch_names, **extra) -> None:
    """检查点按 ID 存：card_ids 是卡牌身份嵌入和 seen 的行次序，arch_names 是原型嵌入的行次序。
    结构常数（宽、层数、注意力头数、画像长度、路线类数）、头集和训练过的头名也存；extra 是训练器添的
    （路线聚类、切分规则、权重、训练记录）。"""
    torch.save({"state": model.state_dict(), "card_ids": list(card_ids), "arch_names": list(arch_names),
                "vocab": len(card_ids), "decks": model.deck.num_embeddings - 1, "profiles": model.profiles,
                "route_classes": model.route.out_features, "dim": model.dim, "heads": model.blocks[0].heads,
                "layers": len(model.blocks), "head_set": M.head_set_name(model.heads), "trained": sorted(model.heads),
                **extra}, path)


def read_checkpoint(path) -> dict:
    return torch.load(path, map_location="cpu", weights_only=False)


def load_model(path, device, card_ids=None, arch_names=None, heads=None) -> Net:
    """读检查点。card_ids / arch_names 给了就按卡牌 ID、按原型名对齐：两边都有的行照搬，新卡和原型是网络自己的
    小初值行（seen 是 0），检查点有而新词表没有的卡行留在 model.carried、原型行留在 model.carried_arch 里。
    不给就按存盘时的词表原样读。heads 给了就只算这些头，不给用检查点里训练过的头（trained）。
    指针网络之前的检查点（没有 route_classes）和没有卡牌 ID 的在这里就报错，不会错着读。"""
    saved = read_checkpoint(path)
    saved_ids = saved.get("card_ids")
    if saved_ids is None:
        raise ValueError(f"{path}: the checkpoint carries no card IDs (it was saved before format 3); it cannot be loaded by ID")
    if "route_classes" not in saved:
        raise ValueError(f"{path}: the checkpoint has no route_classes (it predates the pointer network and cannot be loaded)")
    saved_arch = saved.get("arch_names")
    sizes = dict(dim=saved["dim"], heads=saved["heads"], layers=saved["layers"],
                 profiles=saved.get("profiles", S.PROFILE_LEN), route_classes=saved["route_classes"])
    trained = tuple(saved.get("trained") or HEAD_SETS["v2"])
    if card_ids is None:
        if arch_names is not None and saved_arch is not None and list(arch_names) != list(saved_arch):
            raise ValueError(f"{path}: the archetype names differ from the checkpoint's and no card vocabulary was given to align by")
        model = Net(saved["vocab"], decks=saved["decks"], **sizes).to(device)
        model.load_state_dict(saved["state"])
        model.carried, model.carried_arch = {}, {}
        model.set_heads(heads or trained)
        return model.eval()
    ids = list(card_ids)
    align_arch = arch_names is not None
    decks = max(1, len(arch_names)) if align_arch else saved["decks"]
    if align_arch and saved_arch is None and decks != saved["decks"]:
        raise ValueError(f"{path}: the checkpoint carries no archetype names; its deck table cannot be rebuilt for {decks} archetypes")
    model = Net(len(ids), decks=decks, **sizes).to(device)
    model.carried, model.carried_arch = {}, {}
    old = Net(saved["vocab"], decks=saved["decks"], **sizes).to(device)
    old.load_state_dict(saved["state"])
    rows = {cid: i for i, cid in enumerate(saved_ids)}
    have = set(ids)
    with torch.no_grad():
        for j, cid in enumerate(ids):
            i = rows.get(cid)
            if i is not None:
                model.card.weight[j].copy_(old.card.weight[i])
                model.seen[j] = old.seen[i]
        model.carried = {cid: old.card.weight[i].detach().cpu().clone() for cid, i in sorted(rows.items()) if cid not in have}
        if align_arch and saved_arch is not None:
            seats = {name: k for k, name in enumerate(saved_arch)}
            held = set(arch_names)
            for j, name in enumerate(arch_names):
                k = seats.get(name)
                if k is not None:
                    model.deck.weight[j].copy_(old.deck.weight[k])
            model.carried_arch = {name: old.deck.weight[k].detach().cpu().clone() for name, k in sorted(seats.items()) if name not in held}
    state = dict(saved["state"])
    state["card.weight"] = model.card.weight.detach().clone()
    state["deck.weight"] = model.deck.weight.detach().clone() if align_arch and saved_arch is not None else saved["state"]["deck.weight"]
    state["seen"] = model.seen.detach().clone()
    model.load_state_dict(state)
    model.set_heads(heads or trained)
    return model.eval()


# ---- 评估表 ---------------------------------------------------------------------------------

def is_mulligan(s: S.Samples, idx) -> np.ndarray:
    """这些决定里哪些是换牌决定（种类 0；其余的种类是 1，普通决定）。"""
    return np.asarray(s.kind[idx]) == 0


def stage_of(s: S.Samples, idx) -> np.ndarray:
    """每个决定的阶段（0 到 3，照 STAGES 的次序）：换牌；然后按对局计数器的回合分 1–4、5–8、9 以后。"""
    turn = s.turn[idx].astype(np.int32)
    return np.where(is_mulligan(s, idx), 0, np.where(turn <= 4, 1, np.where(turn <= 8, 2, 3))).astype(np.int8)


def auc(score, positive) -> float:
    """排序能力（Mann-Whitney）：分数相同的取平均名次。正例或负例一方为空时是 nan。"""
    score = np.asarray(score, dtype=np.float64)
    positive = np.asarray(positive, dtype=bool)
    n_pos, n_neg = int(positive.sum()), int((~positive).sum())
    if not n_pos or not n_neg:
        return float("nan")
    _, inverse, counts = np.unique(score, return_inverse=True, return_counts=True)
    ends = np.cumsum(counts)
    ranks = ((ends - counts + 1 + ends) / 2.0)[inverse]
    return float((ranks[positive].sum() - n_pos * (n_pos + 1) / 2) / (n_pos * n_neg))


def calibration(prediction, outcome, records=None, bins: int = 10) -> tuple[list, float]:
    """校准十档：每档的决定数、预测的平均值、实际的胜率（给了局号就算每档的局数）；
    总体的校准误差 ECE 是各档 |预测均值 − 实际| 按决定数加权。"""
    prediction = np.asarray(prediction, dtype=np.float64)
    outcome = np.asarray(outcome, dtype=np.float64)
    index = np.minimum((prediction * bins).astype(int), bins - 1)
    rows, ece = [], 0.0
    for b in range(bins):
        chosen = index == b
        n = int(chosen.sum())
        predicted = float(prediction[chosen].mean()) if n else float("nan")
        actual = float(outcome[chosen].mean()) if n else float("nan")
        if n:
            ece += n / max(len(prediction), 1) * abs(predicted - actual)
        rows.append({"bin": f"{b / bins:.1f}-{(b + 1) / bins:.1f}", "decisions": n,
                     "records": int(len(np.unique(records[chosen]))) if records is not None else n,
                     "predicted": predicted, "actual": actual})
    return rows, float(ece)


def damage_controls(s: S.Samples, kinds: np.ndarray, idx) -> dict:
    """只看伤害的对照（12-16 第 6 节第 4 条）：终结 = 我方场面攻击力 + 英雄攻击力 − 对方英雄（血 + 甲），
    威胁 = 对方的对我。英雄行的第 3 格在自己的回合含武器、别人的回合不含，所以英雄攻击力取英雄行和武器行的较大者；
    场面攻击力是我的随从行第 3 格的和。分段算，内存里不放全表。"""
    out = {"win_now": np.zeros(len(idx), dtype=np.float64), "lose_soon": np.zeros(len(idx), dtype=np.float64)}
    for lo in range(0, len(idx), S.KIND_CHUNK):
        part = np.asarray(idx[lo:lo + S.KIND_CHUNK], dtype=np.int64)
        state, start = s.lengths()[part], s.start[part]
        kind = _take(kinds, start, state, STATE_ROWS, -1)
        attack = _take(s.num[:, 3], start, state, STATE_ROWS, 0).astype(np.float64)
        health = _take(s.num[:, 4], start, state, STATE_ROWS, 0).astype(np.float64)
        armor = _take(s.num[:, 0], start, state, STATE_ROWS, 0).astype(np.float64)
        out["win_now"][lo:lo + len(part)] = (attack * (kind == 8)).sum(1) + np.maximum(attack[:, MY_HERO], attack[:, MY_WEAPON]) \
            - health[:, THEIR_HERO] - armor[:, THEIR_RESOURCE]
        out["lose_soon"][lo:lo + len(part)] = (attack * (kind == 9)).sum(1) + np.maximum(attack[:, THEIR_HERO], attack[:, THEIR_WEAPON]) \
            - health[:, MY_HERO] - armor[:, MY_RESOURCE]
    return out


def card_names(path=None) -> dict:
    """卡牌 ID → 官方名（facts/league/source/cards.zh.json，只拿来显示）；文件不在就只有卡号。"""
    path = Path(path) if path else NAMES_FILE
    if not path.is_file():
        return {}
    return {row["id"]: row["name"] for row in json.loads(path.read_text(encoding="utf-8"))}


def named(card: str, names: dict) -> str:
    return f"{card} {names[card]}" if card in names else card


class FixedWinRate:
    """固定胜率基线（12-16 第 6 节第 1 条）：按分组求训练种子上的实际胜率，给留出的局查表。
    换牌的决定按（我的牌表、对方职业、先后手）分组——换牌时模型不知道对方的原型，只看得见职业；
    之后按（我的牌表、对方原型、先后手）。训练集里局数不到 BASE_MIN_GAMES 的组退到粗一层的组，最后退到总体胜率。
    平局算 0.5。"""

    def __init__(self, s: S.Samples, records):
        records = np.asarray(records, dtype=np.int64)
        records = records[s.finished[records] == 1]
        won = (s.winner[records] == s.record_seat()[records]).astype(np.float64)
        won[s.winner[records] == 0] = 0.5
        self.tables = {"mulligan": defaultdict(lambda: [0.0, 0]), "play": defaultdict(lambda: [0.0, 0])}
        self.total = [float(won.sum()), float(len(won))]
        for when in self.tables:
            for key, value in zip(self._keys(s, records, when), won):
                for part in self._backoff(*key):
                    table = self.tables[when][part]
                    table[0] += value
                    table[1] += 1

    @staticmethod
    def _backoff(deck: str, opp: str, first) -> tuple:
        return ((deck, opp, first), (deck, first), (deck, opp), (deck,), (opp, first), (opp,), (first,))

    @staticmethod
    def _keys(s: S.Samples, records, when: str) -> list:
        deck = [key if key else "" for key in s.my_deck[records].tolist()]
        if when == "mulligan":
            opp = [s.arch_classes[a] if 0 <= a < len(s.arch_classes) else "?" for a in s.their_arch[records].tolist()]
        else:
            opp = [s.arch_names[a] if 0 <= a < len(s.arch_names) else "?" for a in s.their_arch[records].tolist()]
        return [(d, o, int(f)) for d, o, f in zip(deck, opp, s.first[records] == s.record_seat()[records])]

    def __call__(self, s: S.Samples, idx) -> np.ndarray:
        """这些决定的基线胜率。"""
        idx = np.asarray(idx, dtype=np.int64)
        out = np.zeros(len(idx), dtype=np.float64)
        stage = stage_of(s, idx)
        base = self.total[0] / max(self.total[1], 1)
        for when, chosen in (("mulligan", stage == 0), ("play", stage != 0)):
            if not chosen.any():
                continue
            places = np.nonzero(chosen)[0]
            for place, key in zip(places, self._keys(s, s.game[idx][chosen], when)):
                table = self.tables[when]
                out[place] = next((table[part][0] / table[part][1] for part in self._backoff(*key)
                                   if part in table and table[part][1] >= BASE_MIN_GAMES), base)
        return out


def evaluation_groups(stage: np.ndarray, archetypes) -> list:
    """评估表的分组：全部、四个阶段、每个对手原型（全部阶段）。"""
    groups = [("all decisions", np.ones(len(stage), dtype=bool))]
    groups += [(name, stage == i) for i, name in enumerate(STAGES)]
    groups += [(f"opponent {name}", archetypes == name) for name in sorted(set(archetypes.tolist()))]
    return groups


def _value_scores(prediction, outcome) -> dict:
    if not len(prediction):
        return {"decisions": 0, "mean": float("nan"), "brier": float("nan"), "log loss": float("nan")}
    return {"decisions": int(len(prediction)), "mean": float(prediction.mean()),
            "brier": float(((prediction - outcome) ** 2).mean()), "log loss": log_loss(prediction, outcome)}


def _terminal(prediction, target, has, control) -> dict:
    """终结或威胁：标签纯为 0 或纯为 1 的决定上的 AUC（模型的、只看伤害的对照的）和「预测不低于 0.8 的里面有多少真是」；
    另给全部有标签的决定上的 Brier。"""
    prediction, target, has, control = (np.asarray(x) for x in (prediction, target, has, control))
    pure = has & ((target <= 0) | (target >= 1))
    positive = target[pure] >= 1
    high = prediction[pure] >= 0.8
    return {"decisions": int(pure.sum()), "positives": int(positive.sum()),
            "auc": auc(prediction[pure], positive), "control auc": auc(control[pure], positive),
            "at least 0.8": {"decisions": int(high.sum()), "right": int(positive[high].sum())},
            "brier": float(((prediction[has] - target[has]) ** 2).mean()) if has.any() else float("nan"),
            "labelled": int(has.sum())}


def _softmax(logits: np.ndarray) -> np.ndarray:
    e = np.exp(logits - logits.max(1, keepdims=True))
    return e / e.sum(1, keepdims=True)


def _route(logits, s: S.Samples, t: Targets, idx, stage, routes: S.Routes, names: dict) -> dict:
    """路线：赢了的留出记录上的分类准确率（一条记录按它的全部决定的平均概率来判），每一类几局、判对多少、
    拿哪几张卡称呼（卡号加官方名，后面是比这副牌表赢了的局的平均多打出几张）；另给逐个决定的准确率（分阶段）。"""
    has = t.has_route[idx]
    if not has.any():
        return {"records": 0}
    raw = np.asarray(logits[has], dtype=np.float64)
    probabilities = _softmax(raw)
    games, classes, keys = s.game[idx][has], t.route_class[idx][has], s.route_keys()[s.game[idx][has]]
    order = np.argsort(games, kind="stable")
    games, classes, keys, probabilities, raw = games[order], classes[order], keys[order], probabilities[order], raw[order]
    starts = np.concatenate([[0], np.flatnonzero(np.diff(games)) + 1])
    counts = np.diff(np.concatenate([starts, [len(games)]]))
    predicted = (np.add.reduceat(probabilities, starts) / counts[:, None]).argmax(1)
    truth, decks = classes[starts], keys[starts]
    picked, stages = raw.argmax(1), np.asarray(stage)[has][order]      # stage 已经是 idx 这些决定的
    out = {"records": int(len(starts)), "accuracy": float((predicted == truth).mean()), "by stage": {}, "classes": []}
    for i, name in enumerate(STAGES):
        chosen = stages == i
        out["by stage"][name] = {"decisions": int(chosen.sum()),
                                 "accuracy": float((picked[chosen] == classes[chosen]).mean()) if chosen.any() else float("nan")}
    representatives = routes.representatives(s.vocab)
    for key, c in sorted(set(zip(decks.tolist(), truth.tolist()))):
        mine = (decks == key) & (truth == c)
        rep = representatives.get(key, [])
        out["classes"].append({"deck": key, "class": c, "records": int(mine.sum()),
                               "predicted right": float((predicted[mine] == c).mean()),
                               "mean turns": rep[c]["turns"] if c < len(rep) else None,
                               "cards": [f"{named(card, names)} +{weight}" for card, weight in (rep[c]["cards"] if c < len(rep) else [])]})
    return out


def _belief(probability, s: S.Samples, t: Targets, idx, stage, archetypes) -> dict:
    """信念（12-17 第 7 节）：首选命中率和对数损失，分阶段、分对方的原型；基线是「按占比猜」——在候选行里挑占比最大的
    原型。锁定：首选概率不低于 0.9 的决定里对的占多少、这样的决定占多少。"""
    has = t.has_belief[idx]
    if not has.any():
        return {}
    probability = np.asarray(probability, dtype=np.float64)
    candidates = t.candidate[idx]
    shares = np.asarray(s.arch_shares, dtype=np.float64) if len(s.arch_shares) else np.ones(max(len(s.arch_names), 1))
    prior = np.where(candidates >= 0, shares[np.clip(candidates, 0, max(len(shares) - 1, 0))], 0.0)
    prior = prior / np.maximum(prior.sum(1, keepdims=True), 1e-12)
    top, top_prob, truth = probability.argmax(1), probability.max(1), t.belief_row[idx]
    rows = np.arange(len(truth))
    loss = -np.log(np.clip(probability[rows, truth], 1e-12, None))
    base_loss = -np.log(np.clip(prior[rows, truth], 1e-12, None))

    def row(mask):
        mask = np.asarray(mask, dtype=bool) & has
        if not mask.any():
            return None
        locked = mask & (top_prob >= 0.9)
        return {"decisions": int(mask.sum()), "top-1": float((top[mask] == truth[mask]).mean()),
                "baseline top-1": float((prior[mask].argmax(1) == truth[mask]).mean()),
                "log loss": float(loss[mask].mean()), "baseline log loss": float(base_loss[mask].mean()),
                "locked share": float(locked.sum() / mask.sum()),
                "locked right": float((top[locked] == truth[locked]).mean()) if locked.any() else float("nan")}

    return {"all": row(np.ones(len(idx), dtype=bool)),
            "by stage": {name: row(stage == i) for i, name in enumerate(STAGES)},
            "by archetype": {name: row(archetypes == name) for name in sorted(set(archetypes.tolist()))}}


def _policy(p: dict, s: S.Samples, idx, stage) -> dict:
    """策略：和老师吻合的比例，分阶段、分 phase；换牌整手留对的比例。只在带着答案的普通决定上比动作。"""
    labelled = s.label[idx] >= 0
    mulligan = labelled & is_mulligan(s, idx)
    plain = labelled & ~is_mulligan(s, idx)
    out = {"agreement": agreement_rows(p["logits"], s, idx, plain), "by stage": {}, "by phase": {}}
    for i, name in enumerate(STAGES):
        out["by stage"][name] = (mulligan_row(p["keep"], s, idx, mulligan) if i == 0 and "keep" in p
                                 else None if i == 0 else agreement_rows(p["logits"], s, idx, plain & (stage == i)))
    for phase, name in PHASES.items():
        out["by phase"][name] = agreement_rows(p["logits"], s, idx, plain & (s.phase[idx] == phase))
    if "keep" in p:
        out["mulligan"] = mulligan_row(p["keep"], s, idx, mulligan)
    return out


def _unseen(counts, archetypes) -> dict:
    """输入里带着训练时没见过的卡的决定占多少（评估器设计第 8 节），按对方的原型分。"""
    counts = np.asarray(counts)
    by = {name: float((counts[archetypes == name] > 0).mean()) for name in sorted(set(archetypes.tolist())) if (archetypes == name).any()}
    return {"share": float((counts > 0).mean()) if len(counts) else float("nan"), "decisions": int((counts > 0).sum()), "by archetype": by}


def evaluate_models(s: S.Samples, kinds: np.ndarray, idx, t: Targets, base: np.ndarray, controls: dict, models: list, device,
                    routes: S.Routes | None = None, names: dict | None = None, batch: int = 512) -> dict:
    """几个模型在留出的决定上的评估表。models 是 [{label, head_set, model}]；回的字典按节分（value、calibration、
    terminal、route、belief、policy、unseen）。"""
    idx = np.asarray(idx, dtype=np.int64)
    games, stage = s.game[idx], stage_of(s, idx)
    archetypes = np.array([s.arch_names[a] if 0 <= a < len(s.arch_names) else "unknown" for a in s.their_arch[games].tolist()], dtype=object)
    known, y = t.has_outcome[idx], t.outcome[idx]
    table = []
    for title, chosen in evaluation_groups(stage, archetypes):
        records = int(len(np.unique(games[chosen])))
        picked = chosen & known
        table.append({"name": title, "records": records, "few": records < FEW, "decisions": int(picked.sum()),
                      "actual": float(y[picked].mean()) if picked.any() else float("nan"),
                      "sources": {"constant 0.5": _value_scores(np.full(int(picked.sum()), 0.5), y[picked]),
                                  "fixed win rate": _value_scores(base[picked], y[picked])}})
    result = {"value": table, "models": [], "calibration": {}, "terminal": {}, "route": {}, "belief": {}, "policy": {}, "unseen": {}}
    for entry in models:
        label = entry["label"]
        p = predict(entry["model"], s, kinds, idx, device, batch, t)
        result["models"].append({"label": label, "head_set": entry["head_set"], "outputs": list(p)})
        if "value" in p:
            for row, (_, chosen) in zip(table, evaluation_groups(stage, archetypes)):
                picked = chosen & known
                row["sources"][label] = _value_scores(p["value"][picked], y[picked])
            bins, ece = calibration(p["value"][known], y[known], games[known])
            by = {}
            for name in sorted(set(archetypes.tolist())):
                take = (archetypes == name) & known
                if take.any():
                    by[name] = dict(zip(("bins", "ece"), calibration(p["value"][take], y[take], games[take])))
            result["calibration"][label] = {"bins": bins, "ece": ece, "by archetype": by}
        result["terminal"][label] = {head: _terminal(p[head], getattr(t, head)[idx], t.has_roll[idx], controls[head])
                                     for head in ("win_now", "lose_soon") if head in p}
        if "route" in p and routes is not None:
            result["route"][label] = _route(p["route"], s, t, idx, stage, routes, names or {})
        if "belief" in p:
            result["belief"][label] = _belief(p["belief"], s, t, idx, stage, archetypes)
        if "logits" in p:
            result["policy"][label] = _policy(p, s, idx, stage)
        result["unseen"][label] = _unseen(p["unseen"], archetypes)
    return result


def acceptance(result: dict) -> dict:
    """12-16 第 8 节的五条，给每个 v2 模型算一遍过没过。第二条是分组的表本身：局数不足的组、比基线差的组各列出来，
    不判过没过（passed 是 None）；第五条要 V 和现状两个模型在同一张表里才有。"""
    out = {}
    labels = [model["label"] for model in result["models"]]
    sets = {model["label"]: model["head_set"] for model in result["models"]}
    by_name = {row["name"]: row for row in result["value"]}
    for label in labels:
        if sets[label] != "v2" or label not in result["calibration"]:
            continue
        lines = {}
        stages = {}
        for name in ("all decisions", *STAGES):
            sources = by_name[name]["sources"]
            if label in sources:
                gap = sources["fixed win rate"]["brier"] - sources[label]["brier"]
                stages[name] = {"brier below the baseline": gap, "passed": bool(gap >= 0.01)}
        lines["1 beats the fixed win-rate baseline by 0.01"] = {
            "passed": bool(stages) and all(line["passed"] for line in stages.values()), "by stage": stages}
        groups = [row for row in result["value"] if row["name"].startswith("opponent ")]
        lines["2 per opponent archetype"] = {
            "groups": len(groups), "fewer than 200 records": [row["name"] for row in groups if row["few"]],
            "worse than the baseline": [row["name"] for row in groups if label in row["sources"]
                                        and row["sources"][label]["brier"] > row["sources"]["fixed win rate"]["brier"]]}
        calibration_of = result["calibration"][label]
        counted = [b for b in calibration_of["bins"] if b["records"] >= FEW]
        worst = max((abs(b["predicted"] - b["actual"]) for b in counted), default=float("nan"))
        lines["3 calibration"] = {"passed": bool(len(counted) and worst < 0.05 and calibration_of["ece"] < 0.03), "worst bin gap": worst,
                                  "ece": calibration_of["ece"], "bins counted": len(counted),
                                  "bins under 200 records": [b["bin"] for b in calibration_of["bins"] if b["records"] < FEW]}
        lines["4 terminal and threat beat the damage-only control"] = {
            head: {"auc": row["auc"], "control auc": row["control auc"], "passed": bool(row["auc"] > row["control auc"])}
            for head, row in result["terminal"].get(label, {}).items()}
        others = [other for other in labels if other != label and sets[other] in ("value", "v1")]
        if others:
            above = {other: by_name["all decisions"]["sources"][label]["brier"] - by_name["all decisions"]["sources"][other]["brier"]
                     for other in others}
            lines["5 auxiliary heads do not hurt the value head"] = {"passed": all(gap <= 0.005 for gap in above.values()), "brier above": above}
        out[label] = lines
    return out


def _num(value, digits: int = 4, width: int = 7) -> str:
    if value is None or value != value:
        return " " * (width - 3) + "nan"
    return f"{value:{width}.{digits}f}"


def _pct(value) -> str:
    return "   nan " if value is None or value != value else f"{value:6.1%}"


def print_evaluation(result: dict) -> None:
    """把评估表打成能读的文本（数字都在 RESULT 那一行的 JSON 里）。"""
    held = result["held out"]
    print(f"held out: {held['records']} records from {held['seeds']} seeds, {held['decisions']} usable decisions;"
          f" the other {held['train records']} records ({held['train seeds']} seeds) trained on;"
          f" split rule: seed mod {result['split']['mod']} < {result['split']['below']}"
          + ("" if result["split"]["from checkpoints"] else " (no checkpoint carried it: the default)"), flush=True)
    for model in result["models"]:
        print(f"model {model['label']}: head set {model['head_set']}, outputs {', '.join(model['outputs'])}")
    dropped = result["dropped"]
    print(f"held-out decisions that do not fit the network: {dropped['over 512 actions']} with more than 512 actions,"
          f" {dropped['over 171 rows']} with more than 171 state rows", flush=True)
    labels = [model["label"] for model in result["models"]]
    sources = ["constant 0.5", "fixed win rate", *labels]
    width = max(15, *(len(name) for name in sources)) + 2

    def cell(scores, kind=None):
        if not scores:
            return " " * (width - 2)
        return (f"{_num(scores['brier'])}/{_num(scores['log loss'])}" if kind is None else _num(scores[kind])).rjust(width - 1) + " "

    print("\nvalue (价值) by stage: Brier / log loss on held-out decisions with an outcome")
    print(f"{'stage':<16}{'decisions':>9} {'actual':>6} " + "".join(f"{name:>{width - 1}} " for name in sources))
    for row in result["value"][:1 + len(STAGES)]:
        print(f"{row['name']:<16}{row['decisions']:>9} {_num(row['actual']):>6} "
              + "".join(cell(row["sources"].get(name)) for name in sources))
    print("\nvalue by opponent archetype: records, actual win rate, mean predicted and Brier per source; * marks fewer than"
          f" {FEW} records (no conclusion)")
    print(f"{'archetype':<28}{'records':>8} {'actual':>6} " + " ".join(f"{'mean ' + name:>{width - 2}}" for name in labels)
          + " | " + " ".join(f"{name:>{width - 2}}" for name in sources))
    for row in result["value"][1 + len(STAGES):]:
        scores = row["sources"]
        means = " ".join((f"{scores[name]['mean']:{width - 2}.3f}" if name in scores else f"{'-':>{width - 2}}") for name in labels)
        briers = " ".join((f"{scores[name]['brier']:{width - 2}.4f}" if name in scores else f"{'-':>{width - 2}}") for name in sources)
        print(f"{(row['name'][9:] + (' *' if row['few'] else '')):<28}{row['records']:>8} {_num(row['actual']):>6} {means} | {briers}")
    for label, table in result["calibration"].items():
        print(f"\ncalibration (校准) {label}: ECE {table['ece']:.4f} (line 3 wants under 0.03);"
              f" bins with fewer than {FEW} records are marked * and not judged")
        print(f"{'bin':<8}{'decisions':>9}{'records':>8}{'predicted':>10}{'actual':>8}{'gap':>8}")
        for b in table["bins"]:
            print(f"{b['bin']:<8}{b['decisions']:>9}{b['records']:>8}{_num(b['predicted']):>10}{_num(b['actual']):>8}"
                  f"{_num(b['predicted'] - b['actual']):>8}{' *' if b['records'] < FEW else ''}")
        if len(table["by archetype"]) > 1:
            print("ECE by opponent archetype: " + ", ".join(f"{name} {part['ece']:.4f}" for name, part in table["by archetype"].items()))
    for label, heads in result["terminal"].items():
        if not heads:
            continue
        print(f"\nterminal (终结 win_now) and threat (威胁 lose_soon) {label}: AUC on decisions whose rollouts were all-or-nothing,"
              " against the damage-only control")
        print(f"{'head':<10}{'decisions':>9}{'positives':>10}{'auc':>8}{'control':>8}{'brier':>8}{'>=0.8':>8}{'right':>7}{'share':>8}")
        for head, row in heads.items():
            high = row["at least 0.8"]
            share = high["right"] / high["decisions"] if high["decisions"] else float("nan")
            print(f"{head:<10}{row['decisions']:>9}{row['positives']:>10}{_num(row['auc']):>8}{_num(row['control auc']):>8}"
                  f"{_num(row['brier']):>8}{high['decisions']:>8}{high['right']:>7}{_pct(share):>8}")
    for label, route in result["route"].items():
        if not route.get("records"):
            print(f"\nroute (路线) {label}: no won held-out record carries a route class")
            continue
        print(f"\nroute (路线) {label}: accuracy on won held-out records, deciding each record by the mean probability over its decisions;"
              " per decision by stage: " + ", ".join(f"{name} {_num(part['accuracy'])} ({part['decisions']})" for name, part in route["by stage"].items()))
        print(f"{route['records']:>8}{_num(route['accuracy']):>9}   by class (records, predicted right, mean turns, representative cards):")
        for c in route["classes"]:
            print(f"{'':<17}class {c['class']} of {c['deck']}: {c['records']} records, predicted right {_pct(c['predicted right']).strip()},"
                  f" mean turns {c['mean turns']}; cards: {', '.join(c['cards']) or '-'}")
    for label, belief in result["belief"].items():
        print(f"\nbelief (信念) {label}: top-1 hit rate and log loss; baseline = guess the archetype with the largest share among the candidates;"
              " locked = top-1 probability at least 0.9")
        print(f"{'group':<26}{'decisions':>9}{'top-1':>8}{'baseline':>9}{'log loss':>9}{'baseline':>9}{'locked':>8}{'right':>8}")
        for title, row in [("all decisions", belief["all"]), *belief["by stage"].items(),
                           *[(f"opponent {name}", part) for name, part in belief["by archetype"].items()]]:
            if row:
                print(f"{title:<26}{row['decisions']:>9}{_pct(row['top-1']):>8}{_pct(row['baseline top-1']):>9}{_num(row['log loss']):>9}"
                      f"{_num(row['baseline log loss']):>9}{_pct(row['locked share']):>8}{_pct(row['locked right']):>8}")
    for label, policy in result["policy"].items():
        print(f"\npolicy (策略) {label}: agreement with the teacher {_num(policy['agreement']['agreement'], 3)}"
              f" ({policy['agreement']['decisions']} labelled ordinary decisions); by stage:")
        for name, part in policy["by stage"].items():
            if part:
                print(f"  {name:<12}" + (f"mulligan exact {_num(part['exact'], 3)}, per card {_num(part['per card'], 3)} ({part['decisions']})"
                                         if "exact" in part else f"agreement {_num(part['agreement'], 3)} ({part['decisions']})"))
        print("  by phase: " + ", ".join(f"{name} {_num(part['agreement'], 3)} ({part['decisions']})" for name, part in policy["by phase"].items()))
    print("\nunseen cards (没见过的卡): held-out decisions whose input carries a card never seen in training")
    for label, unseen in result["unseen"].items():
        print(f"  {label}: {_pct(unseen['share']).strip()} ({unseen['decisions']} decisions); by opponent archetype: "
              + ", ".join(f"{name} {share:.1%}" for name, share in unseen["by archetype"].items()))
    for label, lines in result["acceptance"].items():
        print(f"\nacceptance (12-16 第 8 节) {label}:")
        for title, line in lines.items():
            if title.startswith("1 "):
                detail = ", ".join(f"{name}: {part['brier below the baseline']:+.4f} {'ok' if part['passed'] else 'FAIL'}"
                                   for name, part in line["by stage"].items())
            elif title.startswith("2 "):
                detail = (f"{line['groups']} groups; fewer than 200 records: {', '.join(line['fewer than 200 records']) or 'none'};"
                          f" worse than the baseline: {', '.join(line['worse than the baseline']) or 'none'}")
            elif title.startswith("3 "):
                detail = (f"worst gap among counted bins {_num(line['worst bin gap'])} ({line['bins counted']} counted,"
                          f" {len(line['bins under 200 records'])} under {FEW}), ECE {_num(line['ece'])}")
            elif title.startswith("4 "):
                detail = ", ".join(f"{head}: {_num(part['auc'])} against control {_num(part['control auc'])} {'ok' if part['passed'] else 'FAIL'}"
                                   for head, part in line.items())
            else:
                detail = ", ".join(f"{other} {gap:+.4f}" for other, gap in line["brier above"].items()) + " (limit +0.005)"
            verdict = "not judged" if line.get("passed") is None else ("PASS" if line["passed"] else "FAIL")
            print(f"  {title:<52} {verdict:<10} {detail}")
    print(flush=True)


def evaluate(args) -> int:
    """评估表：留出的种子（切分规则从检查点读，几个模型不一致就报错）、几个模型并排。"""
    device = torch.device(args.device)
    paths = [Path(path) for path in args.models]
    checkpoints = [read_checkpoint(path) for path in paths]
    rules = {(c["split"]["mod"], c["split"]["below"]) for c in checkpoints if c.get("split")}
    if len(rules) > 1:
        raise ValueError(f"the checkpoints were fitted on different holdout splits: {sorted(rules)}; the table would compare different decisions")
    mod, below = rules.pop() if rules else split_rule(HOLDOUT_FRACTION)
    s = S.load(S.files_in(Path(args.samples)), seats=[int(x) for x in args.seats] if args.seats else None)
    kinds = s.row_kinds()
    hold_game = holdout_mask(s.seed, mod, below)
    all_idx = usable(s)
    idx = all_idx[hold_game[s.game[all_idx]]]
    routes = next((S.Routes.from_json(c["route"], s.vocab) for c in checkpoints if c.get("route")), None)
    t = targets(s, routes)
    names = card_names(args.names)
    base = FixedWinRate(s, np.nonzero(~hold_game)[0])(s, idx)
    controls = damage_controls(s, kinds, idx)
    labels, seen_labels = [], {}
    for path in paths:
        label = seen_labels.get(path.stem, 0)
        seen_labels[path.stem] = label + 1
        labels.append(path.stem if label == 0 else f"{path.stem}~{label}")
    models = [{"label": label, "head_set": c.get("head_set", "?"), "model": load_model(path, device, card_ids=s.vocab, arch_names=s.arch_names)}
              for label, path, c in zip(labels, paths, checkpoints)]
    result = evaluate_models(s, kinds, idx, t, base, controls, models, device, routes, names)
    held_records = np.nonzero(hold_game)[0]
    result["held out"] = {"seeds": int(len(np.unique(s.seed[held_records]))), "records": int(len(held_records)),
                          "decisions": int(len(idx)), "train seeds": int(len(np.unique(s.seed[~hold_game]))),
                          "train records": int((~hold_game).sum())}
    result["split"] = {"mod": mod, "below": below, "from checkpoints": any(c.get("split") for c in checkpoints)}
    fits = np.zeros(s.decisions, dtype=bool)
    fits[all_idx] = True
    result["dropped"] = {"over 512 actions": int((hold_game[s.game] & ~fits & (s.action_lengths() > ACTION_ROWS)).sum()),
                         "over 171 rows": int((hold_game[s.game] & (s.lengths() > STATE_ROWS)).sum())}
    result["line"] = {f"seat {seat}": line_stats(s, np.intersect1d(held_records, seat_games(s, int(seat))), int(seat)) for seat in np.unique(s.seat)}
    result["acceptance"] = acceptance(result)
    result["samples"] = s.tag
    print_evaluation(result)
    # 负责人真实对局的文件（tag 带 owner-replay，ReplaySamples 转出来的）单独一行吻合率：模型的镜子是负责人，
    # 不是模拟器里的老师。没有这样的文件就不出这一行。
    owners = owner_sources(s.tag)
    if owners:
        owner_idx = idx[np.isin(s.source[s.game[idx]], owners)]
        if len(owner_idx):
            agreed = {label: agreement_rows(predict(entry["model"], s, kinds, owner_idx, device, t=t)["logits"], s, owner_idx, s.label[owner_idx] >= 0)
                      for label, entry in zip(labels, models) if "logits" in entry["model"].output_names}
            result["owner agreement"] = agreed
            for label, row in agreed.items():
                print(f"负责人吻合率 {label} {_num(row['agreement'], 3)}（{row['decisions']} 个决定）")
    out = Path(args.out) if args.out else paths[0].with_suffix(".table.json")
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(result, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"table written to {out}")
    print("RESULT " + json.dumps(result, ensure_ascii=False))
    return 0


# ---- fit ------------------------------------------------------------------------------------

def routes_line(routes: S.Routes, carried: bool = False) -> str:
    """路线聚类的读数：每副牌表聚了几局、各类几局、特征卡几张、组内离散曲线和它的拐点。
    carried：中心是从 --init 的检查点带过来的（这些数是当时拟合时的），新出现的牌表才是这次聚的。"""
    parts = [f"routes: {routes.classes} classes (model.ROUTE_CLASSES), "
             + ("centres carried from --init for the decks it already knew, fitted on the training seeds' won records only for new decks"
                if carried else "fitted on the training seeds' won records only")]
    for key in routes.keys:
        deck = routes.decks[key]
        curve = deck["spread"]
        parts.append(f"{key}: {deck['games']} won training records, class sizes {deck['sizes']}, {len(deck['cards'])} feature cards,"
                     f" within-cluster share for 1..{len(curve)} classes {' '.join(f'{share:.3f}' for share in curve)}"
                     f" (knee at {S.knee(curve)})")
    return "; ".join(parts)


def fit(args) -> int:
    device = torch.device(args.device)
    if device.type == "cuda":       # TF32 是 fit 的开关：矩阵乘用 10 位的尾数，损失照旧是单精度；对拍（parity）不用它
        torch.backends.cuda.matmul.allow_tf32 = bool(args.tf32)
        torch.backends.cudnn.allow_tf32 = bool(args.tf32)
        torch.set_float32_matmul_precision("high" if args.tf32 else "highest")
    tf32 = bool(args.tf32) and device.type == "cuda"
    started = time.time()
    paths = S.files_in(Path(args.samples)) + (S.files_in(Path(args.extra)) if args.extra else [])
    s = S.load(paths, seats=[int(x) for x in args.seats] if args.seats else None)
    kinds = s.row_kinds()
    mod, below = split_rule(args.holdout_frac)
    hold_game = holdout_mask(s.seed, mod, below)
    all_idx = usable(s)
    hold = hold_game[s.game[all_idx]]
    train_idx, hold_idx = all_idx[~hold], all_idx[hold]
    train_won = np.nonzero(s.won() & ~hold_game)[0]
    heads = tuple(args.heads)
    weights = {**DEFAULT_WEIGHTS, **args.weights}
    trained = tuple(head for head in HEADS if head in heads and weights.get(head, 0) > 0)
    if "value" not in trained:
        raise ValueError("the head set has no value head to fit: the holdout Brier is the stop rule")
    if not len(train_idx) or not len(hold_idx):
        raise ValueError(f"nothing to {'train on' if not len(train_idx) else 'hold out'}: {len(train_idx)} training decisions,"
                         f" {len(hold_idx)} held-out; check --holdout-frac and the seeds")
    dim, layers, attention = M.SIZES[args.size]
    init = read_checkpoint(Path(args.init)) if args.init else None
    if init is not None and (init["dim"], init["layers"], init["heads"]) != (dim, layers, attention):
        raise ValueError(f"--size {args.size} is {(dim, layers, attention)} but --init {args.init} was fitted at "
                         f"{(init['dim'], init['layers'], init['heads'])}; pass the matching --size")
    if init is not None and init.get("route"):
        routes = S.Routes.from_json(init["route"], s.vocab).extended(s, train_won, args.seed)
    else:
        routes = S.Routes.fit(s, train_won, M.ROUTE_CLASSES, seed=args.seed)
    t = targets(s, routes)
    print(f"samples: {s.decisions} decisions in {s.games} records from {len(paths)} files ({len(train_idx)} decisions to train on,"
          f" {len(hold_idx)} held out of {int(hold_game.sum())} records; {len(all_idx)} of {s.decisions} fit the network);"
          f" vocabulary {len(s.vocab)} cards, {len(s.arch_names)} archetypes; holdout rule: seed mod {mod} < {below};"
          f" loaded and labelled in {time.time() - started:.1f} s", flush=True)
    print(routes_line(routes, carried=init is not None and bool(init.get("route"))), flush=True)
    torch.manual_seed(args.seed)
    model = (load_model(Path(args.init), device, card_ids=s.vocab, arch_names=s.arch_names, heads=trained) if init is not None else
             Net(len(s.vocab), dim=dim, heads=attention, layers=layers, decks=max(1, len(s.arch_names)), head_set=trained).to(device))
    model.mark_seen(training_cards(s, train_idx))
    decay, free = model.decay_parameters()
    optimiser = torch.optim.AdamW([{"params": decay, "weight_decay": args.decay}, {"params": free, "weight_decay": 0.0}], lr=args.lr)
    per_epoch = math.ceil(len(train_idx) / args.batch)
    schedule = torch.optim.lr_scheduler.CosineAnnealingLR(optimiser, per_epoch * args.epochs)
    print(f"model: size {args.size}, {sum(parameter.numel() for parameter in model.parameters()):,} parameters on {device};"
          f" heads {', '.join(trained)} (weights {', '.join(f'{head} {weights[head]:g}' for head in trained)});"
          f" {int(model.seen.sum())} cards seen; {float((s.label[train_idx] >= 0).mean()):.1%} of the training decisions carry an answer,"
          f" {int(t.has_roll[train_idx].sum())} carry rollout labels, {int(t.has_route[train_idx].sum())} are in won games with a route class,"
          f" {int(t.has_belief[train_idx].sum())} carry a belief target; {per_epoch} steps per epoch of batch {args.batch};"
          f" AdamW lr {args.lr:g} on a cosine schedule, weight decay {args.decay:g} (0 on the two embedding tables), clip {args.clip};"
          f" stops when the held-out Brier has not improved for {args.patience} epochs"
          + (f"; continuing from {args.init}" if init is not None else ""), flush=True)
    bucketing = (f" ({BUCKET_BATCHES} batches to a chunk, bands of {BUCKET_ROWS} state rows and of action rows by powers of two,"
                 " mulligan decisions spread over every batch, the batch order shuffled)") if args.buckets else ""
    print(f"sampling: batches {'length-bucketed' if args.buckets else 'in the shuffled order'}{bucketing}; TF32 {'on' if tf32 else 'off'};"
          f" prefetch {'on' if args.prefetch else 'off'};"
          f" samples {'memory-mapped from ' + s.cache if s.cache else 'decoded into memory'}", flush=True)
    best, best_state, best_epoch, stale, history = None, None, 0, 0, []
    epochs_bar = tqdm(range(1, args.epochs + 1), desc="fit", unit="epoch", disable=False, mininterval=2.0)
    for epoch in epochs_bar:
        model.train()
        order = np.random.default_rng(args.seed + epoch).permutation(train_idx)
        totals, parts, clock, steps = 0.0, defaultdict(float), time.time(), 0
        source = iterate(s, kinds, order, args.batch, device, t, bucket=args.buckets, seed=[args.seed, epoch])
        # 预取开着时这一步的损失推迟到下一步开头再 .item()：主线程不用等这一步的 GPU 算完就能排下一步的核，GPU 不空等
        # 主线程发指令；读到的数和当场读一模一样。预取关着就和以前一样当场读。
        late, pending = bool(args.prefetch), None
        with tqdm(prefetch(source, device, PREFETCH_DEPTH if args.prefetch else 0), total=per_epoch,
                  desc=f"epoch {epoch}/{args.epochs}", unit="batch", leave=False, disable=False,
                  mininterval=2.0) as batches_bar:
            for steps, batch in enumerate(batches_bar, 1):
                if pending is not None:
                    totals += pending[0].item()
                    for key, value in pending[1].items():
                        parts[key] += value.item()
                loss, each = loss_of(model, batch, weights, numbers=not late)
                optimiser.zero_grad()
                loss.backward()
                torch.nn.utils.clip_grad_norm_(model.parameters(), args.clip)
                optimiser.step()
                schedule.step()
                if late:
                    pending = (loss.detach(), each)
                else:
                    totals += loss.item()
                    for key, value in each.items():
                        parts[key] += value
                if steps % 16 == 0:
                    batches_bar.set_postfix_str(f"loss {totals / steps:.4f}")
        if pending is not None:
            totals += pending[0].item()
            for key, value in pending[1].items():
                parts[key] += value.item()
        trained_for = time.time() - clock
        model.eval()
        result = score(model, s, kinds, hold_idx, device, t=t)
        result.update(epoch=epoch, **{"train loss": totals / max(1, steps), "train losses": {key: value / max(1, steps) for key, value in parts.items()},
                                      "train seconds": round(trained_for, 1), "evaluate seconds": round(time.time() - clock - trained_for, 1),
                                      "lr": schedule.get_last_lr()[0]})
        history.append(result)
        print(f"epoch {epoch}/{args.epochs}: loss {result['train loss']:.4f}"
              f" ({', '.join(f'{key} {value:.4f}' for key, value in result['train losses'].items())}); held out: {brief(result)};"
              f" {result['train seconds']} s train, {result['evaluate seconds']} s evaluate", flush=True)
        epochs_bar.set_postfix_str(f"loss {result['train loss']:.4f}, held out {brief(result)}")
        if best is None or result["brier"] < best["brier"] - 1e-6:
            best, best_epoch, stale = result, epoch, 0
            best_state = {key: value.detach().cpu().clone() for key, value in model.state_dict().items()}
        else:
            stale += 1
            if stale >= args.patience:
                print(f"stopped early: the held-out Brier has not improved for {stale} epochs (best {best['brier']:.4f} at epoch {best_epoch})", flush=True)
                break
    model.load_state_dict(best_state)
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    routes_json = routes.to_json(s.vocab)
    cache = s.cache
    if cache is not None:                         # 缓存目录记相对当前目录的（和 --samples 的记法一样）；跨盘符的没有相对路径，照实
        try:
            cache = os.path.relpath(cache)
        except ValueError:
            pass
    fit_record = {"epochs run": len(history), "best epoch": best_epoch, "best held-out brier": best["brier"], "stopped early": stale >= args.patience,
                  "held-out result": best, "history": history, "seconds": round(time.time() - started, 1),
                  "size": args.size, "lr": args.lr, "batch": args.batch, "weight decay": args.decay, "clip": args.clip,
                  "patience": args.patience, "epoch cap": args.epochs, "seed": args.seed, "init": args.init,
                  "buckets": bool(args.buckets), "tf32": tf32, "prefetch": bool(args.prefetch), "cache": cache}
    data = {"files": len(paths), "samples": str(args.samples), "extra": args.extra, "records": s.games, "decisions": s.decisions,
            "trained decisions": len(train_idx), "held-out decisions": len(hold_idx)}
    save_model(model, out.with_suffix(".pt"), s.vocab, s.arch_names, split={"mod": mod, "below": below, "fraction": below / mod},
               route=routes_json, weights={head: weights[head] for head in trained}, fit=fit_record, data=data)
    if importlib.util.find_spec("onnx") is None:      # 系统的 Python 没有 onnx：检查点照常存，导出要在训练用的虚拟环境里做
        exported = None
        print(f"onnx is not installed in this Python: {out.with_suffix('.onnx')} was not written (the checkpoint was);"
              " export it with the training venv", flush=True)
    else:
        export(model, out.with_suffix(".onnx"), card_vocab=s.vocab, arch_vocab=s.arch_names,
               metadata={"route_centres": json.dumps(routes_json, ensure_ascii=False)})
        exported = str(out.with_suffix(".onnx"))
    names = card_names()
    summary = {"model": str(out), "onnx": exported, "checkpoint": str(out.with_suffix(".pt")), "size": args.size,
               "heads": list(trained), "outputs": list(model.output_names), "split": {"mod": mod, "below": below}, "data": data,
               "routes": {key: routes.representatives(s.vocab)[key] for key in routes.keys}, "fit": fit_record}
    out.with_suffix(".json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"wrote {out.with_suffix('.pt')}, {exported or 'no .onnx (onnx missing)'} and {out.with_suffix('.json')}; best held-out brier {best['brier']:.4f}"
          f" at epoch {best_epoch} of {len(history)}; {time.time() - started:.1f} s", flush=True)
    print(f"fit exports in the samples' vocabulary ({len(s.vocab):,} cards); for the engine's current one align it by card ID:"
          f" python -I -B tools/train_league.py export --model {out.with_suffix('.pt')} --card-vocab <the engine's card ids, one a line>"
          f" --arch-vocab <its archetype names, one a line> --out <prefix>", flush=True)
    print("RESULT " + json.dumps(summary, ensure_ascii=False))
    return 0


# ---- export ---------------------------------------------------------------------------------

def export_aligned(args) -> int:
    """export 命令：把检查点对齐到给定的卡牌词表和原型词表（引擎现在的），写给模拟器用的三个文件。训练照旧在样本自己的
    词表上（状态行是按它编码的）；引擎的词表换了（皮肤英雄、皮肤技能、硬币这些别名并成了一张卡，又添了新卡）以后，模拟器
    装不下按样本词表导出的 ONNX（NeuralPolicy.Session 核对元数据里的词表），所以要按卡牌 ID 再对齐一遍（load_model）：
    两边都有的行是训过的那些，一位不差；词表里新来的行是网络自己的初值、seen 是 0；检查点有而词表没有的行丢掉，只数个数。
    原型按名字同理。路线聚类和类数按卡牌 ID 原样带着：词表里没有聚类点名叫的卡也不碍事（那一列的特征恒是 0，读作没见过），
    只在账里点出来。
    写 <out>.onnx（和 fit 导出的是同一张图；元数据 card_vocab / arch_vocab 就是这两个文件的内容）、<out>.pt（对齐后的检查点：
    parity、evaluate、下一轮的 --init 直接读）、<out>.json（对账：带过来多少、新来多少、丢掉多少，新来的和丢掉的 ID 都列出来）。
    这个 Python 里没有 onnx 时后两个照写、回 2：ONNX 要用训练的虚拟环境导。"""
    device = torch.device(args.device)
    cards, archs = read_vocab(args.card_vocab), read_vocab(args.arch_vocab)
    for what, names in (("card vocabulary", cards), ("archetype vocabulary", archs)):
        repeated = sorted({name for name in names if names.count(name) > 1})
        if repeated:
            raise ValueError(f"{what} names {', '.join(repeated)} twice; every line is one row of the model at the engine's index")
    if not cards:
        raise ValueError(f"{args.card_vocab}: the card vocabulary is empty")
    source = Path(args.model)
    saved = read_checkpoint(source)
    if saved.get("arch_names") is None:
        raise ValueError(f"{source}: the checkpoint names no archetypes; its deck table cannot be aligned by name")
    torch.manual_seed(args.seed)          # 新来的行是网络的初值：种子定了，同一份检查点、同一份词表导出的一模一样
    model = load_model(source, device, card_ids=cards, arch_names=archs)
    fresh = [card for card in cards if card not in set(saved["card_ids"])]
    fresh_arch = [name for name in archs if name not in set(saved["arch_names"])]
    route = saved.get("route")
    feature = sorted({card for deck in route["decks"].values() for card in deck["cards"]}) if route else []
    account = {
        "source": str(source), "seed": args.seed,
        "cards": {"total": len(cards), "carried": len(cards) - len(fresh), "fresh": len(fresh), "dropped": len(model.carried),
                  "fresh ids": fresh, "dropped ids": list(model.carried)},
        "archetypes": {"total": len(archs), "carried": len(archs) - len(fresh_arch), "fresh": len(fresh_arch),
                       "dropped": len(model.carried_arch), "fresh names": fresh_arch, "dropped names": list(model.carried_arch)},
        "route": {"classes": route["classes"] if route else 0, "feature cards": len(feature),
                  "feature cards missing": [card for card in feature if card not in set(cards)]}}
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    exported = None
    if importlib.util.find_spec("onnx") is None:
        print(f"onnx is not installed in this Python: {out.with_suffix('.onnx')} was not written (the aligned checkpoint and its account"
              f" were); export it with the training venv", flush=True)
    else:
        export(model, out.with_suffix(".onnx"), card_vocab=cards, arch_vocab=archs,
               metadata={"route_centres": json.dumps(route, ensure_ascii=False)} if route else None)
        exported = str(out.with_suffix(".onnx"))
    save_model(model, out.with_suffix(".pt"), cards, archs, **{key: saved[key] for key in ("split", "route", "weights", "fit") if key in saved},
               export=account)
    summary = {"model": str(out), "source": str(source), "onnx": exported, "checkpoint": str(out.with_suffix(".pt")),
               "card vocab": str(args.card_vocab), "arch vocab": str(args.arch_vocab), **account,
               "head_set": M.head_set_name(model.heads), "outputs": list(model.output_names)}
    out.with_suffix(".json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    missing = len(account["route"]["feature cards missing"])
    print(f"export: {len(cards):,} cards ({account['cards']['carried']:,} carried, {len(fresh)} fresh, {len(model.carried)} dropped);"
          f" {len(archs)} archetypes ({account['archetypes']['carried']} carried, {len(fresh_arch)} fresh, {len(model.carried_arch)} dropped);"
          f" route {account['route']['classes']} classes on {len(feature)} feature cards ({missing} not in this vocabulary);"
          f" heads {summary['head_set']}; wrote {exported or 'no .onnx (onnx missing)'}, {out.with_suffix('.pt')} and {out.with_suffix('.json')}",
          flush=True)
    print("RESULT " + json.dumps(summary, ensure_ascii=False))
    return 0 if exported else 2


# ---- parity ---------------------------------------------------------------------------------

DUMP_OUTPUTS = ("logits", "value", "win_now", "lose_soon", "keep", "belief", "route")


def dump_batch(record: dict) -> dict:
    """模拟器 --dump-model 写的一行（C# 的键名：Card、Card2、Deck、Num、Hand、Mine、Theirs、Counts 是状态行，
    ActionCard、ActionCard2、ActionNum 是动作张量，DeckProfiles、DeckValid 是卡组画像）摆成网络的 13 个输入
    （状态行补到 171、动作行补到 512）。补的空行照模拟器的摆法：没有卡是 -1、种类 0；候选行没有原型时 valid 也是 0。"""
    hand, mine, theirs, counts = (record[key] for key in ("Hand", "Mine", "Theirs", "Counts"))
    actions = len(record["ActionCard"])
    n = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
    if len(record["Card"]) != n:
        raise ValueError(f"the record holds {len(record['Card'])} state rows, its head says {n}")
    card, card2 = np.full((1, STATE_ROWS), -1, dtype=np.int64), np.full((1, STATE_ROWS), -1, dtype=np.int64)
    deck = np.full((1, STATE_ROWS), -1, dtype=np.int64)
    num = np.zeros((1, STATE_ROWS, S.WIDTH), dtype=np.float32)
    kind = np.zeros((1, STATE_ROWS), dtype=np.int64)
    valid = np.zeros((1, STATE_ROWS), dtype=np.float32)
    a_card, a_card2 = np.full((1, ACTION_ROWS), -1, dtype=np.int64), np.full((1, ACTION_ROWS), -1, dtype=np.int64)
    a_num = np.zeros((1, ACTION_ROWS, S.WIDTH), dtype=np.float32)
    a_valid, action = np.zeros((1, ACTION_ROWS), dtype=np.float32), np.zeros((1, ACTION_ROWS), dtype=np.float32)
    card[0, :n], card2[0, :n], deck[0, :n] = record["Card"], record["Card2"], record["Deck"]
    num[0, :n] = np.array(record["Num"], dtype=np.float32).reshape(n, S.WIDTH)
    kind[0, :n] = S.row_kinds(np.arange(n), hand, mine, theirs, counts)
    valid[0, :n] = 1
    valid[0, :n][(kind[0, :n] == S.CANDIDATE_KIND) & (deck[0, :n] < 0)] = 0
    if actions:
        a_card[0, :actions], a_card2[0, :actions] = record["ActionCard"], record["ActionCard2"]
        a_num[0, :actions] = np.array(record["ActionNum"], dtype=np.float32).reshape(actions, S.WIDTH)
        a_valid[0, :actions] = 1
        action[0, :actions] = 1
    # 卡组画像 dump 里带着；万一缺了按全 0 补（C# 那一侧喂的也得是同一份，两边才吃的是同一个输入）。
    deck_num = np.array(record.get("DeckProfiles", np.zeros((9, S.PROFILE_LEN))), dtype=np.float32).reshape(1, 9, S.PROFILE_LEN)
    deck_valid = np.array(record.get("DeckValid", np.zeros(9)), dtype=np.float32).reshape(1, 9)
    return dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid, a_card=a_card, a_card2=a_card2,
                a_num=a_num, a_valid=a_valid, is_action=action, deck_num=deck_num, deck_valid=deck_valid)


def parity(args) -> int:
    """torch 对 onnxruntime：一批随机输入（批 4，种子 0）；给了 --samples 再加一批真实的决定（前 --limit 个能进网络的）；
    给了 --dump 再和模拟器里 ONNX Runtime 算出来的逐个决定、逐个输出比（dump 的值四舍五入到 6 位小数）。
    模型按 ONNX 元数据里的词表对齐装载，两边吃的是同一套卡牌序号；比的是 ONNX 实际导出的那些输出。"""
    import onnxruntime

    device = torch.device(args.device)
    torch.backends.cuda.matmul.allow_tf32 = False            # 对拍按严格的单精度比：TF32 只是 fit 的开关
    torch.set_float32_matmul_precision("highest")
    given = Path(args.model)
    model_path = given.with_suffix("") if given.suffix == ".pt" else given      # 给前缀或 <前缀>.pt 都行
    session = onnxruntime.InferenceSession(str(model_path.with_suffix(".onnx")), providers=["CPUExecutionProvider"])
    meta = session.get_modelmeta().custom_metadata_map
    names = meta["outputs"].split("\n") if meta.get("outputs") else list(OUTPUTS)
    card_ids = meta["card_vocab"].split("\n") if meta.get("card_vocab") else None
    arch_names = meta["arch_vocab"].split("\n") if meta.get("arch_vocab") else None
    model = load_model(model_path.with_suffix(".pt"), device, card_ids=card_ids, arch_names=arch_names)
    if list(model.output_names) != names:
        raise ValueError(f"{model_path.with_suffix('.onnx')}: its metadata lists outputs {names}, the checkpoint's heads give {list(model.output_names)}")
    worst = defaultdict(float)

    def against_onnx(arrays: dict, what: str) -> None:
        with torch.no_grad():
            values = model(**{key: torch.from_numpy(value).to(device) for key, value in arrays.items()})
        for name, value in zip(names, values):
            mine, theirs = value.cpu().numpy(), session.run([name], arrays)[0]
            if name == "unseen":
                worst[f"{what}: unseen onnx against torch (decisions that differ)"] += int((mine != theirs).sum())
            else:
                worst[f"{what}: {name} onnx against torch"] = max(worst[f"{what}: {name} onnx against torch"],
                                                                  float(np.abs(mine.astype(np.float64) - theirs).max()))

    rng = np.random.default_rng(0)
    against_onnx(bench_feeds(rng, 4, len(card_ids) if card_ids else model.vocab, len(arch_names) if arch_names else model.deck.num_embeddings - 1),
                 "random batch")
    if args.samples:
        s = S.load(S.files_in(Path(args.samples)), seats=[int(x) for x in args.seats] if args.seats else None)
        if card_ids is not None and list(card_ids) != list(s.vocab):
            same = min(len(card_ids), len(s.vocab))
            first = next((k for k in range(same) if card_ids[k] != s.vocab[k]), same)
            theirs = s.vocab[first] if first < len(s.vocab) else "（样本词表到此为止）"
            mine = card_ids[first] if first < len(card_ids) else "（模型词表到此为止）"
            raise ValueError(
                f"{model_path.with_suffix('.onnx')}: its vocabulary ({len(card_ids)} cards) differs from the samples' "
                f"({len(s.vocab)}), first at index {first} ({theirs} against {mine}); the samples' batch numbers are "
                f"indices of the samples' own vocabulary, so this comparison is meaningless. An engine-aligned model "
                f"(tools/train_league.py export) takes parity --dump: the simulator feeds the engine's encoding.")
        idx = usable(s)[:args.limit]
        for part in iterate(s, s.row_kinds(), idx, 64, "cpu", trim=False):      # ONNX 是满形状：171 行、512 个动作
            against_onnx({key: value.numpy() for key, value in part.tensors.items()}, "real batch")
    records = 0
    if args.dump:
        for line in Path(args.dump).read_text(encoding="utf-8").splitlines():
            if not line.startswith("{"):
                continue
            record = json.loads(line)
            arrays = dump_batch(record)
            actions, held = len(record["ActionCard"]), min(record["Hand"], HAND_ROWS)
            with torch.no_grad():
                mine = {name: value.numpy() for name, value in zip(names, model(**{key: torch.from_numpy(value) for key, value in arrays.items()}))}
            for name in names:
                if name not in record or name == "unseen":
                    continue
                if name == "logits":
                    gap = float(np.abs(mine[name][0, :actions] - record[name]).max()) if actions else 0.0
                elif name == "keep":
                    gap = float(np.abs(mine[name][0, :held] - record[name][:held]).max()) if held else 0.0
                elif name in ("belief", "route"):
                    # 向量输出（信念 8 个、路线每类一个）：模拟器 dump 的是它那次推理拿到的整行，逐个比；宽度不一样就是错。
                    dumped = np.asarray(record[name], dtype=np.float64).reshape(-1)
                    gap = float(np.abs(mine[name][0].reshape(-1) - dumped).max()) if len(dumped) == len(mine[name][0]) else float("inf")
                else:
                    gap = abs(float(mine[name][0]) - record[name])
                worst[f"{name} torch against the simulator"] = max(worst[f"{name} torch against the simulator"], gap)
            records += 1
    differences = {key: value for key, value in worst.items() if "unseen" not in key}
    mismatches = sum(value for key, value in worst.items() if "unseen" in key)
    ok = max(differences.values(), default=0.0) < 1e-4 and mismatches == 0
    print("parity: " + "; ".join(f"{key} {value:.2e}" if "unseen" not in key else f"{key} {int(value)}" for key, value in worst.items())
          + f"; dump decisions {records}; {'ok' if ok else 'FAILED'}")
    print("RESULT " + json.dumps({"model": str(model_path), "outputs": names, "dump decisions": records, "worst differences": dict(worst), "ok": ok}))
    return 0 if ok else 1


# ---- bench ----------------------------------------------------------------------------------

def read_vocab(path: str) -> list[str]:
    """词表文件：一行一个 ID（fixture.py 的 --card-vocab / --arch-vocab 同一款：去空白，跳过空行）。"""
    return [line.strip() for line in Path(path).read_text(encoding="utf-8").splitlines() if line.strip()]


def sizes_arg(text: str) -> list[str]:
    """--sizes：逗号隔开的规模名，必须是 SIZES 的键。"""
    names = [x.strip().upper() for x in text.split(",") if x.strip()]
    unknown = [x for x in names if x not in M.SIZES]
    if unknown:
        raise argparse.ArgumentTypeError(f"unknown size {', '.join(unknown)}: SIZES holds {', '.join(sorted(M.SIZES))}")
    return names


def int_list(text: str) -> list[int]:
    """--batch：逗号隔开的整数。"""
    out = [int(x) for x in text.split(",") if x.strip()]
    if not out:
        raise argparse.ArgumentTypeError("no batch size given")
    return out


def weights(text: str) -> dict:
    """--weights：头名=权重，逗号隔开，例如 route=0,belief=0.5。没给的头用 DEFAULT_WEIGHTS。"""
    out = {}
    for item in text.split(","):
        if item.strip():
            head, weight = item.split("=")
            if head.strip() not in HEADS:
                raise argparse.ArgumentTypeError(f"unknown head {head.strip()!r}: the heads are {', '.join(HEADS)}")
            out[head.strip()] = float(weight)
    return out


def heads_arg(text: str) -> tuple:
    try:
        return M.head_set_arg(text)
    except ValueError as error:
        raise argparse.ArgumentTypeError(str(error)) from None


def bench_feeds(rng: np.random.Generator, batch: int, vocab: int, decks: int) -> dict:
    """满形状的随机输入（状态 171 行、动作 512 行全部有效）：量的是最坏形状的一次推理，不是真实局面的行数。"""
    card = rng.integers(-1, vocab, (batch, STATE_ROWS))
    card2 = rng.integers(-1, vocab, (batch, STATE_ROWS))
    deck = rng.integers(-1, max(1, decks), (batch, STATE_ROWS))
    num = rng.standard_normal((batch, STATE_ROWS, S.WIDTH)).astype(np.float32)
    kind = rng.integers(0, S.KINDS, (batch, STATE_ROWS))
    a_card = rng.integers(-1, vocab, (batch, ACTION_ROWS))
    a_card2 = rng.integers(-1, vocab, (batch, ACTION_ROWS))
    a_num = rng.standard_normal((batch, ACTION_ROWS, S.WIDTH)).astype(np.float32)
    deck_num = rng.standard_normal((batch, 9, S.PROFILE_LEN)).astype(np.float32)
    valid = np.ones((batch, STATE_ROWS), dtype=np.float32)
    a_valid = np.ones((batch, ACTION_ROWS), dtype=np.float32)
    is_action = np.ones((batch, ACTION_ROWS), dtype=np.float32)
    deck_valid = np.ones((batch, 9), dtype=np.float32)
    return dict(zip(INPUTS, (card.astype(np.int64), card2.astype(np.int64), deck.astype(np.int64), num,
                             kind.astype(np.int64), valid, a_card.astype(np.int64), a_card2.astype(np.int64),
                             a_num, a_valid, is_action, deck_num, deck_valid)))


def time_session(session, feeds: dict, runs: int) -> tuple[float, float]:
    """预热 10 次后量 runs 次 session.run（全部输出一次拿）：返回（中位、均值），秒。"""
    for _ in range(10):
        session.run(None, feeds)
    times = []
    for _ in range(runs):
        at = time.perf_counter()
        session.run(None, feeds)
        times.append(time.perf_counter() - at)
    return float(np.median(times)), float(np.mean(times))


def bench(args) -> int:
    """三个规模的时延基准（不读样本文件）：每档一个未训练的 v2 模型（torch.manual_seed(0)），export 出带词表元数据的
    ONNX，onnxruntime 单线程（IntraOpNumThreads=1，和调研口径一致）量一次推理：单条（批 1）和批 32 / 64 的平均
    每条，预热 10 次、量 --runs 次取中位和均值。每档一行，最后 RESULT 一行 JSON。"""
    import onnxruntime

    card_ids = read_vocab(args.card_vocab)
    arch_names = read_vocab(args.arch_vocab)
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    device = torch.device(args.device)
    rng = np.random.default_rng(0)
    results = {}
    for size in args.sizes:
        dim, layers, heads = M.SIZES[size]
        torch.manual_seed(0)
        model = Net(len(card_ids), dim=dim, heads=heads, layers=layers, decks=max(1, len(arch_names))).to(device)
        path = out / f"{size}.onnx"
        export(model, path, card_vocab=card_ids, arch_vocab=arch_names)
        options = onnxruntime.SessionOptions()
        options.intra_op_num_threads = 1
        session = onnxruntime.InferenceSession(str(path), sess_options=options, providers=["CPUExecutionProvider"])
        single = time_session(session, bench_feeds(rng, 1, len(card_ids), len(arch_names)), args.runs)
        leaves = {b: time_session(session, bench_feeds(rng, b, len(card_ids), len(arch_names)), args.runs) for b in args.batch}
        parameters = sum(p.numel() for p in model.parameters())
        results[size] = {"parameters": parameters,
                         "single ms": round(single[0] * 1e3, 3), "single mean ms": round(single[1] * 1e3, 3),
                         **{f"batch {b} ms/leaf": round(leaves[b][0] * 1e3 / b, 4) for b in args.batch},
                         **{f"batch {b} mean ms/leaf": round(leaves[b][1] * 1e3 / b, 4) for b in args.batch}}
        line = f"{size}: {parameters:,} parameters; single {single[0] * 1e3:.2f} ms (mean {single[1] * 1e3:.2f} ms)"
        for b in args.batch:
            line += f"; batch {b}: {leaves[b][0] * 1e3 / b:.3f} ms/leaf (mean {leaves[b][1] * 1e3 / b:.3f} ms)"
        print(line, flush=True)
    print("RESULT " + json.dumps({"sizes": results, "batches": args.batch, "runs": args.runs}))
    return 0


# ---- 命令行 ---------------------------------------------------------------------------------

def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="train the league's value network (seven heads) from simulator samples")
    commands = parser.add_subparsers(dest="command", required=True)
    device = "cuda" if torch.cuda.is_available() else "cpu"
    run = commands.add_parser("fit", help="fit the heads on sample files; holdout split by seed; writes .pt, .onnx and .json")
    run.add_argument("--samples", required=True)
    run.add_argument("--extra", help="more sample files; every game in them takes the same seed rule and mostly trains")
    run.add_argument("--out", required=True, help="path prefix: <out>.pt, <out>.onnx and <out>.json are written")
    run.add_argument("--seats", nargs="*", help="only these seats' decisions (1, 2); default both")
    run.add_argument("--heads", type=heads_arg, default=HEAD_SETS["v2"], help="value (V), v1 (value, policy, keep), v2 (all seven), or head names joined by '+'")
    run.add_argument("--weights", type=weights, default={}, help="head weights, e.g. route=0,belief=0.5; a head with weight 0 is not trained or exported")
    run.add_argument("--epochs", type=int, default=40, help="epoch cap (default 40)")
    run.add_argument("--batch", type=int, default=512)
    run.add_argument("--lr", type=float, default=3e-4)
    run.add_argument("--decay", type=float, default=0.01, help="AdamW weight decay; the two embedding tables always get 0")
    run.add_argument("--clip", type=float, default=1.0)
    run.add_argument("--patience", type=int, default=5, help="stop when the held-out Brier has not improved for this many epochs")
    run.add_argument("--holdout-frac", type=float, default=HOLDOUT_FRACTION, help="share of seeds held out (the rule is written into the checkpoint)")
    run.add_argument("--size", choices=sorted(M.SIZES), default="M")
    run.add_argument("--init", help="continue from this checkpoint (.pt): weights aligned by card ID and archetype name, route centres carried")
    run.add_argument("--seed", type=int, default=1)
    run.add_argument("--device", default=device)
    run.add_argument("--buckets", action=argparse.BooleanOptionalAction, default=False,
                     help="length-bucketed batches (default off: measured worse at two epochs on the shard, held-out Brier 0.209 against 0.2045,"
                          " for 35 s against 50 s an epoch): every 64 batches' decisions are sorted into bands of 8 state rows and of action"
                          " rows by powers of two, mulligan decisions are spread over every batch, the batch order is shuffled")
    run.add_argument("--tf32", action=argparse.BooleanOptionalAction, default=True,
                     help="TF32 for matmuls on CUDA; losses stay fp32; recorded in the checkpoint")
    run.add_argument("--prefetch", action=argparse.BooleanOptionalAction, default=True,
                     help="build the next batches in a background thread while the GPU works")
    run.set_defaults(work=fit)
    look = commands.add_parser("evaluate", help="the evaluation table on the held-out seeds, several models side by side")
    look.add_argument("--models", nargs="+", required=True, help="checkpoints (.pt), e.g. V.pt v1.pt v2.pt")
    look.add_argument("--samples", required=True)
    look.add_argument("--seats", nargs="*")
    look.add_argument("--out", help="where to write the table (JSON); default <first model>.table.json")
    look.add_argument("--names", help="cards.zh.json for official card names in the route table (default facts/league/source/cards.zh.json)")
    look.add_argument("--device", default=device)
    look.set_defaults(work=evaluate)
    check = commands.add_parser("parity", help="torch against onnxruntime on a random batch, a real batch and a simulator dump")
    check.add_argument("--model", required=True, help="a fitted prefix: reads <model>.pt and <model>.onnx (an exported prefix works too)")
    check.add_argument("--dump", help="what the simulator's --dump-model wrote")
    check.add_argument("--samples", help="a directory of sample files: the first --limit usable decisions are checked too")
    check.add_argument("--seats", nargs="*")
    check.add_argument("--limit", type=int, default=2048)
    check.add_argument("--device", default="cpu")
    check.set_defaults(work=parity)
    hand = commands.add_parser("export", help="align a checkpoint to the engine's current vocabularies by card ID and archetype name;"
                                             " writes .onnx, .pt and .json")
    hand.add_argument("--model", required=True, help="a fitted checkpoint (.pt)")
    hand.add_argument("--card-vocab", required=True, help="the engine's card vocabulary: one card ID a line, in the engine's order")
    hand.add_argument("--arch-vocab", required=True, help="the engine's archetype names: one a line, in its order")
    hand.add_argument("--out", required=True, help="path prefix: <out>.onnx, <out>.pt and <out>.json are written")
    hand.add_argument("--seed", type=int, default=0, help="seed of the fresh rows for ids the checkpoint lacks")
    hand.add_argument("--device", default="cpu")
    hand.set_defaults(work=export_aligned)
    how = commands.add_parser("winloss", help="how the Boarlock games of a simulator run were won and lost, by archetype")
    how.add_argument("--run", required=True, help="the run's directory: t-<i>.tsv and shard<i>of6-<seed>-seat<n>.ls4")
    how.add_argument("--seed", type=int, required=True)
    how.set_defaults(work=lambda args: winloss.show(args.run, args.seed))
    mark = commands.add_parser("bench", help="ONNX latency per size on untrained nets (seed 0), onnxruntime single-thread")
    mark.add_argument("--sizes", type=sizes_arg, default="S,M,L", help="comma-separated SIZES keys (default S,M,L)")
    mark.add_argument("--card-vocab", required=True, help="one card id per line (fixture.py's --card-vocab format)")
    mark.add_argument("--arch-vocab", required=True, help="one archetype name per line (fixture.py's --arch-vocab format)")
    mark.add_argument("--out", required=True, help="directory the per-size .onnx files are written to")
    mark.add_argument("--device", default="cpu")
    mark.add_argument("--batch", type=int_list, default=[32, 64], help="comma-separated batch sizes (default 32,64)")
    mark.add_argument("--runs", type=int, default=200, help="timed runs per measurement, after 10 warmups")
    mark.set_defaults(work=bench)
    args = parser.parse_args(argv)
    if getattr(args, "work", None) is fit:
        # 统一日志（tools/league/logsetup.py 是唯一定义处）：fit 这类长跑自己落一份 train 域的任务日志，
        # stdout/stderr（tqdm 的进度条在内）同时镜像进去；stdout 照旧流向调用方，重定向不重定向都有一份。
        from .. import logsetup
        path = logsetup.attach("train", "fit", "train_league.py fit")
        print(f"job log: {path}", flush=True)
    return args.work(args)


if __name__ == "__main__":
    sys.exit(main())
