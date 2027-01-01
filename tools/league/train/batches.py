"""一批决定、标签、损失和打分：样本的切分（按种子留出）、Targets、取批（Batch / 分桶 / 预取）和每个头的损失。"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import queue
import threading
from collections import defaultdict
from fractions import Fraction
from pathlib import Path

import numpy as np
import torch
import torch.nn.functional as F

from . import model as M
from . import samples as S
from .heads import ALL_HEADS, HEAD_OUTPUTS
from .model import HAND_ROWS, Net
from .readback import (QUALITY_BLANK_PLAYED, QUALITY_CRASHED, QUALITY_KNOWN, QUALITY_REPLAY_UNALIGNED,
                       QUALITY_SEARCH_AUDITED, QUALITY_SEARCH_FALLBACK, QUALITY_SEARCH_FAULT, QUALITY_SEARCH_ILLEGAL,
                       QUALITY_SEARCH_OVERFLOW, QUALITY_SEARCH_PADDING, QUALITY_SEARCH_REFUSED, QUALITY_SEARCH_VOCAB_MISSING)

STATE_ROWS = S.MAX_ROWS          # Observation.MaxRows：状态行补空到这个数
ACTION_ROWS = S.MAX_ACTIONS      # Observation.MaxActions：动作行补空到这个数
if (M.STATE_ROWS, M.ACTION_ROWS, M.HAND_OFFSET, M.DECK_SLOTS, M.CANDIDATE_START) != \
        (STATE_ROWS, ACTION_ROWS, S.FIXED_ROWS, 9, S.CANDIDATE_START):
    raise RuntimeError("model.py and samples.py disagree on the row layout")
if (S.FIXED_KINDS[1], S.FIXED_KINDS[2], S.FIXED_KINDS[3], S.FIXED_KINDS[5], S.FIXED_KINDS[6], S.FIXED_KINDS[8]) != \
        (S.MY_RESOURCE_KIND, S.THEIR_RESOURCE_KIND, 1, 3, 4, 6):
    raise RuntimeError("the damage control reads fixed rows 1, 2, 3, 5, 6, 8 by kind; Observation.FixedRows changed")
# 分阶段报吻合率的阶段名：Boarlock V1 的 2–6（换牌单报不走这里；phase 3 起各来源自定义，文件 tag 认来源）。
PHASES = {2: "ordinary", 3: "discard", 4: "feed", 5: "setup", 6: "loop"}
HOLDOUT_FRACTION = 0.1           # 留出多少（按种子）
BUCKET_BATCHES = 64               # 按长度分桶：每这么多批的决定为一段
BUCKET_ROWS = 8                   # 状态行每这么多行一条带（带内保持随机次序）；动作行按 2 的幂分带
TRIM_BATCHES = 256                # 内存映射的样本：每这么多批把行表的页从进程的工作集里放出去一次
LABEL_CHUNK = 128_000             # 标签和见过的卡按这么多决定一段地读行表，读完一段放一次页
PREFETCH_DEPTH = 2                # 预取：队列里最多攒几批

# ---- 留出的切分 -----------------------------------------------------------------------------

def split_rule(fraction: float) -> tuple[int, int]:
    """留出比例写成最简分数 N/D：规则键 mod D 小于 N 的局留出。0.1 是 (10, 1)：十分之一的局。"""
    ratio = Fraction(fraction).limit_denominator(100)
    if ratio <= 0 or ratio >= 1:
        raise ValueError(f"the holdout fraction must be between 0 and 1, got {fraction}")
    return ratio.denominator, ratio.numerator


def holdout_mask(seeds, mod: int, below: int, rule: str = "mod") -> np.ndarray:
    """留出的规则，只此一处（fit 写进检查点带 rule 键，evaluate、parity 从检查点读回来；旧检查点缺 rule 键按 "mod" 读）。
    rule="hash"（fit 现役，fit 发车点显式传）：种子过 splitmix64 再 mod D。种子是连号生成的、先手又按局号奇偶交替，
    直接对种子号 mod 会把留出撞在同一个奇偶上（外审坐实：0.1 留出的验证整段全是同一侧先手），
    早停和选型的 Brier 被先手差污染；哈希把规则和种子数值解耦，两侧先手都按比例进留出。
    rule="mod"（缺省，历史口径）：种子 mod mod 小于 below，旧检查点的数字不变。
    同一个种子的所有记录——两个座位、先后手——种子相同，所以在同一边。"""
    seeds = np.asarray(seeds, dtype=np.int64)
    if rule == "hash":
        x = seeds.astype(np.uint64)
        x = x + np.uint64(0x9E3779B97F4A7C15)
        x = (x ^ (x >> np.uint64(30))) * np.uint64(0xBF58476D1CE4E5B9)
        x = (x ^ (x >> np.uint64(27))) * np.uint64(0x94D049BB133111EB)
        x = x ^ (x >> np.uint64(31))
        return (x % np.uint64(mod)) < np.uint64(below)
    return (seeds % mod) < below


# ---- 标签 -----------------------------------------------------------------------------------

class Targets:
    """每个决定各个头的标签和「有没有标签」（numpy，[决定]）。标签不进输入张量。
    value_lambda 是价值目标的 λ 混合（--value-lambda）：缺省 1.0 不建混合目标（value_target 是 None），
    批次和损失走的与过去完全同一条路，一个数字不变。"""

    def __init__(self, s: S.Samples, routes: S.Routes | None = None, value_lambda: float = 1.0, *, horizon=False):
        outcome = s.outcome()
        self.outcome = np.nan_to_num(outcome, nan=0.0).astype(np.float32)
        self.has_outcome = np.isfinite(outcome)
        self.has_keep = keep_rows(s, slice(None))
        self.horizon = None
        if horizon:
            self.horizon, self.has_horizon = horizon_targets(s)
        valid = s.label_valid()
        # 带扣：有拒答叶的决定没有搜索的判断，search_value() 必须已把它置 NaN（旧文件没有质量块，q 列全 0 自然通过）。
        if s.q_refused is not None and ((s.q_refused > 0) & np.isfinite(s.search_value())).any():
            raise ValueError("a decision with refused leaves carries a search root value: search_value() must blank refused decisions")
        denominator = np.maximum(s.rollout_completed(), 1)
        self.win_now = np.where(valid, s.roll_finish / denominator, 0.0).astype(np.float32)
        self.lose_soon = np.where(valid, s.roll_threat / denominator, 0.0).astype(np.float32)
        self.has_roll = valid
        # 路线只在赢了的局上训练；牌表没有聚类的局没有标签。
        classes = routes.label(s) if routes is not None else np.full(s.games, -1, dtype=np.int16)
        self.route_class = classes[s.game].astype(np.int64)   # 每个决定：它那一局的类号
        self.has_route = (s.won() & (classes >= 0))[s.game]
        # 信念：对方的原型在候选 8 行里是第几行（没有候选行带着它就没有标签）。候选行在状态行表里，一段一段地取、取完一段
        # 把页放出去：整份的表有几 GB，一次全取工作集一下涨到 4.4 GB（在第 0 轮上量的）。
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
        self.value_target = None
        if value_lambda != 1.0:
            if not 0.0 <= value_lambda <= 1.0:
                raise ValueError(f"the value lambda must be within [0, 1], got {value_lambda}")
            self.value_target = _blend_value_target(s, self.outcome, self.has_outcome, value_lambda)

    def take(self, idx: np.ndarray) -> dict:
        """一批决定的标签（torch，float / bool / long）。混合目标只有真的建了才进批。"""
        out = {name: torch.from_numpy(np.asarray(getattr(self, name)[idx])) for name in (
            "outcome", "has_outcome", "win_now", "lose_soon", "has_roll", "route_class", "has_route", "belief_row", "has_belief", "has_keep")}
        if self.horizon is not None:
            out["horizon"] = torch.from_numpy(self.horizon[idx])
            out["has_horizon"] = torch.from_numpy(self.has_horizon[idx])
        if self.value_target is not None:
            out["value_target"] = torch.from_numpy(self.value_target[idx])
        return out


def targets(s: S.Samples, routes: S.Routes | None = None, value_lambda: float = 1.0, *, horizon=False) -> Targets:
    return Targets(s, routes, value_lambda, horizon=horizon)


def horizon_targets(s: S.Samples):
    """用已结束轨迹监督本回合胜、随后一个全局回合内负、随后两个和六个全局回合内胜。

    从己方普通行动开始。计数器按双方全局回合递增，额外回合不能从奇偶恢复，不能解释为精确的行动次数。
    """
    end, seat, turn = s.turns[s.game], s.seat, s.turn.astype(np.int32)
    first, winner = s.first[s.game], s.winner[s.game]
    elapsed = end - turn
    valid = ((s.finished[s.game] == 1) & (s.kind == 1) & (turn > 0) & (elapsed >= 0)
             & np.isin(winner, (1, 2)) & np.isin(seat, (1, 2)) & np.isin(first, (1, 2))
             & (seat == np.where(turn % 2 == 1, first, 3 - first)))
    won = winner == seat
    values = np.column_stack([won & (elapsed == 0), ~won & (elapsed <= 1),
                              won & (elapsed <= 2), won & (elapsed <= 6)])
    values[~valid] = False
    return values.astype(np.float32), valid


def keep_rows(s: S.Samples, idx) -> np.ndarray:
    """每个座位各存一局。搜索座位用自己的留牌作答案（阶段 0），不能反过来当老师。"""
    search = np.zeros(s.games, dtype=bool)
    search[s.game[s.label == -2]] = True
    return (is_mulligan(s, idx) & (s.label[idx] >= 0) & (s.hand[idx] > 0)
            & ~((s.phase[idx] == 0) & search[s.game[idx]]))


def policy_rows(s: S.Samples, idx) -> np.ndarray:
    """可用的普通示范动作。唯一合法动作不提供选择信息。"""
    return (s.kind[idx] == 1) & (s.label[idx] >= 0) & (s.actions[idx] > 1)


def _blend_value_target(s: S.Samples, outcome: np.ndarray, has_outcome: np.ndarray, lam: float) -> np.ndarray:
    """价值目标的 λ 混合（--value-lambda）：目标行 = λ·终局两热 + (1−λ)·搜索根值单点，每行和仍为 1。
    search_value 非 NaN 的决定（label == -2 的搜索自博弈决定，见 Samples.search_value）把 (1−λ) 的质量放到根值
    四舍五入（round-half-up）到的支持点上——选单点不选相邻两格线性分摊，实现简单，且根值本来就只带
    ±(1/(2·(B−1))) 的落格余量；NaN 的决定（换牌、老师、回退）照旧纯终局。损失按 has_outcome 掩码，没打完的
    决定两头都不进损失。回 float32 [决定, VALUE_BINS]。只有分布头（value_bins > 1）的交叉熵路读它；
    旧标量头走 BCE，没有混合可言。"""
    bins = M.VALUE_BINS
    target = np.zeros((s.decisions, bins), dtype=np.float32)
    rows = np.arange(s.decisions)
    # 终局两热：numpy 版的 _two_hot，同一个算式（outcome ∈ {0, 0.5, 1}、bins=17 时三个都是整格单点）。
    position = outcome.astype(np.float64) * (bins - 1)
    floor = np.floor(position)
    low = np.clip(floor.astype(np.int64), 0, bins - 1)
    frac = (position - floor).astype(np.float32)
    target[rows, low] += 1.0 - frac
    np.add.at(target, (rows, np.minimum(low + 1, bins - 1)), frac)    # 同一格的重复下标是加不是盖
    # (1−λ) 的质量挪到根值那一格：只动有搜索值、又有终局标签的决定。
    root = s.search_value()
    at = rows[np.isfinite(root) & has_outcome]
    target[at] *= lam
    point = np.clip(np.floor(root[at].astype(np.float64) * (bins - 1) + 0.5).astype(np.int64), 0, bins - 1)
    target[at, point] += 1.0 - lam
    return target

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

    def __init__(self, s: S.Samples, kinds: np.ndarray, idx, device, t: Targets | None = None, trim: bool = True,
                 weights: np.ndarray | None = None):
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
        self.value_target = None                              # λ 混合开着时 take 给出混合后的目标（[批, bins]）
        for key, value in t.take(idx).items():
            setattr(self, {"route_class": "route", "belief_row": "belief"}.get(key, key), _to_device(value, device, self.pinned))
        self.action_mask = self.tensors["is_action"]
        # 答案是访问次数的决定（-2）：目标分布是归一后的访问次数，和合法清单同序。
        counted = np.nonzero(s.label[idx] == -2)[0]
        self.visit_target = None
        if len(counted):
            dense = np.zeros((len(idx), acts), dtype=np.float32)
            for row, visits in visit_rows(s, idx):
                dense[row, :len(visits)] = visits / visits.sum()
            self.visit_target = _to_device(torch.from_numpy(dense), device, self.pinned)
        # 样本权重（发现池残差偏斜的训练侧补偿，见 sample_weights）：开关不开就是 None，损失走的和过去完全同一条路径。
        self.sample_weight = None
        if weights is not None:
            self.sample_weight = _to_device(torch.from_numpy(np.asarray(weights, dtype=np.float32)[idx]), device, self.pinned)


def bucketed(order, lengths, action_lengths, size: int) -> list:
    """按长度分桶的一个 epoch 的批次（下标数组，次序还没打乱）。order 是打乱过的决定，每 BUCKET_BATCHES × size 个为一段，段里：
    换牌的决定（动作行数 0）按段里的整批数均分，每批 k 个、前几批多一个——换牌头每一步都有梯度，和不分桶时一样（挨着排序
    它们会挤成几批纯换牌的，一轮只有几步在训换牌头：在分片上量到整手留对 1.000 掉到 0.295）；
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
            # 余数限制的是还可多领一张的批次数。最后不到一批的换牌留给 carry。
            share, extra = divmod(min(len(mulligan), whole * size), whole)
            counts = share + (np.arange(whole) < extra)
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
            bucket: bool = False, seed=None, weights: np.ndarray | None = None):
    """一批一批地出 Batch：idx 的次序（fit 给的是打乱过的）切成 batch 个一批，bucket 为真按长度分桶（batch_indices）。
    weights 是每决定的样本权重（fit 在样本权重开关开着时给，见 sample_weights），原样进每一批。
    内存映射来的样本每 TRIM_BATCHES 批把行表的页从工作集里放出去一次（Samples.release），第一批之前也放一次：
    加载、算标签时碰过的页不带进训练里。"""
    idx = np.asarray(idx, dtype=np.int64)
    lengths, action_lengths = s.start[1:] - s.start[:-1], s.astart[1:] - s.astart[:-1]
    for count, part in enumerate(batch_indices(idx, lengths, action_lengths, batch, bucket, seed), 1):
        if count == 1 or (count - 1) % TRIM_BATCHES == 0:
            s.release()
        yield Batch(s, kinds, part, device, t, trim, weights)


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


def sample_partition(s: S.Samples, hold_game: np.ndarray, strict: bool = False):
    """按种子切分可用决定。严格模式整局拒收，原因允许重叠，拒收总数按并集计。"""
    idx = usable(s)
    admitted = np.ones(s.games, dtype=bool)
    report = None
    if strict:
        quality = s.quality if s.quality is not None else np.zeros(s.games, dtype=np.uint16)
        known = (quality & QUALITY_KNOWN) != 0
        crashed = (quality & QUALITY_CRASHED) != 0
        # 搜索决定的单选行没有根值。只有真正存在选择时才校验估值。
        searched = (s.label == -2) & (s.kind == 1) & (s.actions > 1)
        missing_root = np.zeros(s.games, dtype=bool)
        missing_root[s.game[searched & ~(np.isfinite(s.value) & (s.value >= 0) & (s.value <= 1))]] = True
        search_games = np.zeros(s.games, dtype=bool)
        search_games[s.game[s.label == -2]] = True
        # 四类拒答的逐局位（格式 5 起写）：①词表外行严格隔离、③填充（死路/截断）形状可疑、④非法值已作废；
        # 旧文件（没有质量块）这些位恒 0，照旧只按原来的原因拒。
        reasons = {
            "crashed": crashed,
            "unfinished": known & ~crashed & (s.finished == 0),
            "blank_played": (quality & QUALITY_BLANK_PLAYED) != 0,
            "replay_unaligned": (quality & QUALITY_REPLAY_UNALIGNED) != 0,
            "search_fallback": (quality & QUALITY_SEARCH_FALLBACK) != 0,
            "search_unaudited": search_games & ((quality & QUALITY_SEARCH_AUDITED) == 0),
            "search_refused": (quality & QUALITY_SEARCH_REFUSED) != 0,
            "search_fault": (quality & QUALITY_SEARCH_FAULT) != 0,
            "search_overflow": (quality & QUALITY_SEARCH_OVERFLOW) != 0,
            "search_vocab_missing": (quality & QUALITY_SEARCH_VOCAB_MISSING) != 0,
            "search_padding": (quality & QUALITY_SEARCH_PADDING) != 0,
            "search_illegal": (quality & QUALITY_SEARCH_ILLEGAL) != 0,
            "missing_root": missing_root,
            "legacy_unknown": ~known,
        }
        rejected = np.logical_or.reduce(tuple(reasons.values()))
        admitted = ~rejected
        decision_counts = np.bincount(s.game, minlength=s.games)

        def counts(games):
            return {"records": int(games.sum()), "decisions": int(decision_counts[games].sum())}

        report = {"mode": "strict", "reasons": {name: counts(games) for name, games in reasons.items()},
                  "accepted": counts(admitted), "rejected": counts(rejected)}
        # 逐决定的拒答分账：停在拒答叶的决定数、回传了一部分尝试的决定数（旧文件没有质量块，两数都是 0）。
        if s.q_refused is not None:
            report["decisions_refused"] = int((s.q_refused > 0).sum())
            report["decisions_partial"] = int(((s.q_completed > 0) & (s.q_completed < s.q_attempts)).sum())
        idx = idx[admitted[s.game[idx]]]
    hold = hold_game[s.game[idx]]
    return idx[~hold], idx[hold], admitted, report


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


def dump_default():
    """实现判定的权威 dump 的默认路径：路径与重建命令的唯一产地是 tools/league/defshape.py，这里不抄一份。"""
    from league import defshape
    return defshape.DUMP


def _dump_status(path: str) -> dict[str, int]:
    """implemented dump 读成 {卡ID: 0/1}；缺文件、列不是二值都响亮报错并给重建命令——没有近似回退（R12）。"""
    from league import defshape
    try:
        with open(path, encoding="utf-8") as handle:
            lines = handle.read().splitlines()
    except OSError as error:
        raise ValueError(f"the implemented dump is missing: {path}; rebuild it with: {defshape._DUMP_REBUILD}") from error
    status: dict[str, int] = {}
    for line in lines[1:]:                      # 第 0 行是表头 id/implemented/…
        if not line:
            continue
        fields = line.split("\t")
        if len(fields) < 2 or fields[1] not in ("0", "1"):
            raise ValueError(f"{path}: the implemented column is not a binary 0/1 at {line[:80]!r};"
                             f" rebuild with: {defshape._DUMP_REBUILD}")
        status[fields[0]] = int(fields[1])
    return status


def _unimplemented_mask(s: S.Samples, status: dict[str, int], path: str, idx=None) -> np.ndarray:
    """[决定] 布尔：动作行里带未实现卡。卡 ID 不在 dump 里响亮报错。"""
    from league import defshape
    at = np.nonzero(s.acard >= 0)[0]            # 动作行里有卡的那些行（s.acard 是整份样本的动作行表）
    owners = np.repeat(np.arange(s.decisions), s.action_lengths())[at]
    if idx is not None:
        selected = np.zeros(s.decisions, dtype=bool)
        selected[idx] = True
        keep = selected[owners]
        at, owners = at[keep], owners[keep]
    if len(at) == 0:
        return np.zeros(s.decisions, dtype=bool)
    ids = np.asarray(s.vocab, dtype=object)[s.acard[at]]
    uniq, inverse = np.unique(ids, return_inverse=True)
    missing = [str(value) for value in uniq if str(value) not in status]
    if missing:
        shown = ", ".join(missing[:20]) + (f" … ({len(missing)} ids in total)" if len(missing) > 20 else "")
        raise ValueError(f"{path}: card ids in the samples are missing from the implemented dump: {shown};"
                         f" rebuild it with: {defshape._DUMP_REBUILD}")
    unimplemented = np.array([status[str(value)] == 0 for value in uniq])
    counts = np.bincount(owners[unimplemented[inverse]], minlength=s.decisions)
    return counts > 0


def sample_weights(s: S.Samples, weight: float, dump=None, idx=None) -> np.ndarray:
    """发现池残差偏斜的训练侧补偿（权重补偿在训练侧，不进引擎；定界见 tracker 2.3）。
    决定的动作行里带未实现卡（implemented-dump.tsv 的 implemented 列，严格二值）的降到 weight，其余 1；
    动作行没有卡的决定（换牌、无牌动作）不降。dump 文件不在、卡 ID 不在 dump 里、implemented 列不是 0/1，
    都响亮报错并给重建命令——没有近似回退（R12）。weight 为 1 时不该调这里：调用方直接不给权重数组，
    现有训练一个数字都不变。"""
    from league import defshape
    path = defshape.DUMP if dump is None else dump
    mask = _unimplemented_mask(s, _dump_status(path), path, idx)
    return np.where(mask, np.float32(weight), np.float32(1.0)).astype(np.float32)


def unimplemented_exposure(s: S.Samples, dump=None) -> int | None:
    """动作行带未实现卡的决定数——--unimplemented-weight 关着时的准入报告（外审：这些决定不该默默全量进训练）。
    dump 不在、或样本里的卡对不上 dump（测试样本的合成卡牌这类），都返 None（报告写「查不了」）：
    报告不许反过来把 fit 杀掉，响亮报错是降权开关（sample_weights）自己的语义。"""
    from league import defshape
    path = defshape.DUMP if dump is None else dump
    if not Path(path).exists():
        return None
    try:
        return int(_unimplemented_mask(s, _dump_status(path), path).sum())
    except ValueError:
        return None


def unfinished_weights(s: S.Samples, weight: float) -> np.ndarray:
    """没打完的局（卡住/崩溃被记成 unfinished 的）的决定降到 weight，打完的 1；weight 为 1 时调用方不该调这里。
    这些决定的行为标签仍然自洽（局面是真的），但终局收益烂掉了（价值标签已是 NaN），卡住局的重复动作更是把
    坏习惯反复喂给行为头——准入缺口堵法与 unimplemented/waste 同一条乘性权重路。"""
    return np.where(s.finished[s.game] == 0, np.float32(weight), np.float32(1.0)).astype(np.float32)


def criticality_weights(s: S.Samples, alpha: float, idx=None) -> np.ndarray:
    """关键度加权（round-7 感知计划任务 2）：根访问分布越「已定」的决定权重越大，w = 1 + alpha·crit 再整批归一到
    均值 1；crit_d = 1 − H(visits_d)/log(len(visits_d)) 是归一化熵的补（0=均匀、1=全部压在一个动作上），量的是树
    搜索自己有多确定，给损失指出哪些决定值得学。熵只在访问和 >0 的决策上算；没有访问串（换牌、样本没记访问）和
    访问和为 0 的决策 crit=0，只有一个动作的访问串没有均匀可言，crit=1。对数取自然底：H/log(len) 的比值与底无关，
    写死一个只为算式唯一。alpha=0 返回全 1——cli 在旗标缺省 0 时根本不调这里（训练一个数字不变），这个早退是函数
    自己守住「关=全 1」的语义。严格准入时只用训练决定归一，返回值仍按原决定号索引。"""
    column = s.visits
    decisions = range(len(column)) if idx is None else idx
    rows = [column[d] for d in decisions]                   # Ragged（缓存）和 object 数组（解码进内存）都按这一个读法
    if not len(rows):
        return np.ones(s.decisions, dtype=np.float32)
    crit = np.zeros(len(rows), dtype=np.float64)
    by_length: dict[int, list[int]] = {}
    for d, row in enumerate(rows):
        if row is None or not len(row):
            continue
        row = np.asarray(row, dtype=np.float64)
        if (row < 0).any():                                 # 访问次数是计数：负数说明样本坏了，响亮报错不静默
            raise ValueError(f"decision {decisions[d]}: visits hold a negative count: {row.tolist()}")
        if float(row.sum()) <= 0:
            continue
        if len(row) == 1:
            crit[d] = 1.0
            continue
        by_length.setdefault(len(row), []).append(d)
    for length, ds in by_length.items():                    # 熵按长度分组整块算：一串小数组逐个调 numpy 慢一个量级
        block = np.asarray([rows[d] for d in ds], dtype=np.float64)
        p = block / block.sum(axis=1, keepdims=True)
        logp = np.zeros_like(p)
        positive = p > 0
        logp[positive] = np.log(p[positive])                # 0 访问的动作对熵的贡献是 0：不进 log
        crit[ds] = 1.0 - (-(p * logp).sum(axis=1)) / float(np.log(length))
    w = (1.0 + alpha * crit).astype(np.float32)
    normalized = w / w.mean()
    if idx is None:
        return normalized
    all_weights = np.ones(s.decisions, dtype=np.float32)
    all_weights[idx] = normalized
    return all_weights


def merge_weights(base: np.ndarray | None, crit: np.ndarray | None) -> np.ndarray | None:
    """两条权重语义相乘合成（round-7 感知计划任务 2）：残差降权（sample_weights）和关键度加权互为独立的乘性因子，
    合成取乘积两条都不丢；一道关着（None）就原样返回另一道，两道都关返回 None——调用方不给权重数组，训练走老路。"""
    if crit is None:
        return base
    return crit if base is None else base * crit


def waste_weights(s: S.Samples, files, manifest: dict, factor: float) -> np.ndarray | None:
    """空费降权（负责人定的口径）：空费超阈值的局整局降权。manifest 是 tools/league/mana_waste.py 落的
    solostone-mana-waste/1（每文件每局 seat1/seat2 空费、flagged、factor），阈值在造清单时已经用掉，
    这里只认 flagged；files 是 fit 装载的文件名（S.files_in 的序，对齐 s.source 的下标），清单的 files 键按
    文件名对上才生效——清单里没有的文件一个数字不动（向后兼容）。清单记的局数和这份样本文件的局数对不上
    是清单过时，响亮报错：静默对齐会降错局。一个局都没降返回 None——调用方不给权重数组，训练一个数字不变。"""
    entries = manifest.get("files", {})
    weights = np.ones(s.decisions, dtype=np.float32)
    flagged = 0
    for source, name in enumerate(files):
        entry = entries.get(name)
        if entry is None:
            continue
        games = np.nonzero(s.source == source)[0]
        records = entry.get("records", [])
        if len(records) != len(games):
            raise ValueError(f"{name}: the waste manifest holds {len(records)} games, this sample file has {len(games)};"
                             f" regenerate the manifest with mana_waste.py")
        for k, record in enumerate(records):
            if not record.get("flagged"):
                continue
            weights[s.game == games[k]] *= factor
            flagged += 1
    return weights if flagged else None

# ---- 损失、打分 -----------------------------------------------------------------------------

def _masked_mean(values: torch.Tensor, mask: torch.Tensor, weight: torch.Tensor | None = None) -> torch.Tensor:
    """weight 是每决定的样本权重（样本权重开关开着才不是 None）：分子分母同乘，加权的平均和不加权的是同一种量。
    values 是 [决定] 或 [决定, 行]（换牌头的逐行项），权重按决定的维对齐，行的维广播。"""
    if weight is not None:
        mask = mask * weight.reshape(-1, *([1] * (values.ndim - 1)))
    denominator = mask.sum()
    return (values * mask).sum() / torch.where(denominator > 0, denominator, torch.ones_like(denominator))


def _two_hot(outcome: torch.Tensor, bins: int) -> torch.Tensor:
    """价值标签落格：outcome y∈{0, 0.5, 1} 映到支持点上的连续位置 y·(B−1)，质量分给相邻两格（two-hot）。
    y=0.5 且 B=17 时恰落在中间整格、单格；y=0、y=1 也是单格。回 [决定, B] 的概率行（每行和为 1）。"""
    position = outcome.reshape(-1) * (bins - 1)              # 拍平成一维列：batch.outcome 的形状不该影响落格
    low = torch.floor(position)
    frac = position - low
    low = low.long().clamp(0, bins - 1)
    high = (low + 1).clamp(max=bins - 1)                     # y=1 时 low 已是末格，high 收到同一格、加的质量是 0
    target = torch.zeros(position.shape[0], bins, device=outcome.device, dtype=outcome.dtype)
    # src 也取成二维列：一维 [N] 对二维 index 在 scatter_ 里不广播（torch 2.2 直接报维度越界）。
    target.scatter_(1, low[:, None], (1.0 - frac)[:, None])
    return target.scatter_add_(1, high[:, None], frac[:, None])


def _value_loss(out, batch, value_logits: torch.Tensor | None = None):
    """value 头的损失。给了 value_logits（fit 的分布旗标开着，forward 多回的那个）就用交叉熵对 two-hot 标签；
    没有就是过去那条 BCE（标量头、predict/score 的路径）。损失段固定单精度：将来 forward 进 autocast 时，
    logits 的 .float() 把它摘出半精度，今天对 fp32 张量是原样返回、逐位不变。"""
    if value_logits is None:
        return _masked_mean(_binary_loss(out, "value", batch.outcome),
                            batch.has_outcome.float(), batch.sample_weight)
    value_logits = value_logits.float()
    if batch.value_target is None:                 # λ 缺省 1.0：和过去一样当场落格，逐位不变
        target = _two_hot(batch.outcome, value_logits.shape[1])
    else:                                          # λ 混合：批次带着已经混好的目标（Targets 里建的那份）
        if batch.value_target.shape[1] != value_logits.shape[1]:
            raise RuntimeError(f"the blended value target has {batch.value_target.shape[1]} bins,"
                               f" the value head gives {value_logits.shape[1]}")
        target = batch.value_target
    ce = F.cross_entropy(value_logits, target, reduction="none")   # 软目标：−(target·log_softmax) 按行求和
    return _masked_mean(ce, batch.has_outcome.float(), batch.sample_weight)


def _policy_loss(out, batch):
    plain = ((batch.label >= 0) & (batch.mulligan == 0)).float()
    counted = (batch.label == -2).float()
    scores = F.log_softmax(out[HEAD_OUTPUTS["policy"]].masked_fill(batch.action_mask == 0, -1.0e9), dim=1)
    # 答案就是动作块里的下标。换牌的答案是留牌的位掩码、没有答案的是 -1：都不进这一项，它们取下标 0 只为 gather 不越界
    # （一批的动作列只补到这一批最多的动作数，位掩码可以比它大）。
    index = torch.where(plain > 0, batch.label, torch.zeros_like(batch.label))
    picked = scores.gather(1, index.unsqueeze(1)).squeeze(1)
    total = -(picked * plain)
    if batch.visit_target is not None:
        total = total - (scores * batch.visit_target).sum(1)
        # 搜索一次都没访问的决定（整个决定没有产出、策略回退了）目标是全 0：不进分子也不进分母，策略头不从它学。
        counted = counted * (batch.visit_target.sum(1) > 0).float()
    eligible = (plain + counted) * (batch.action_mask.sum(dim=1) > 1).float()
    return _masked_mean(total, eligible, batch.sample_weight)


def _keep_loss(out, batch):
    rows = torch.arange(HAND_ROWS, device=batch.hand.device)
    in_hand = (rows[None, :] < batch.hand[:, None]).float()
    target = ((batch.label[:, None] >> rows[None, :]) & 1).float() * in_hand
    mask = in_hand * batch.has_keep[:, None].float()
    return _masked_mean(F.binary_cross_entropy_with_logits(out[HEAD_OUTPUTS["keep"]], target, reduction="none"),
                        mask, batch.sample_weight)


def _belief_loss(out, batch):
    if "belief_logits" in out:
        ce = F.cross_entropy(out["belief_logits"], batch.belief, reduction="none")
        # 身份消融后候选可能全空。等值占位分数会被归一成均匀分布，实际无效候选的概率为零。
        valid = out["belief_mask"].gather(1, batch.belief[:, None]).squeeze(1).bool()
        ce = torch.where(valid, ce, -float(np.log(1e-8)))
        return _masked_mean(ce, batch.has_belief.float(), batch.sample_weight)
    # belief 回的是概率（合法候选行上的 softmax）：交叉熵就是目标那一行的概率取负对数。
    picked = out[HEAD_OUTPUTS["belief"]].gather(1, batch.belief[:, None]).squeeze(1)
    return _masked_mean(-torch.log(picked.clamp(min=1e-8)), batch.has_belief.float(), batch.sample_weight)


def _binary_loss(out, name, target):
    if name + "_logits" in out:
        return F.binary_cross_entropy_with_logits(out[name + "_logits"], target, reduction="none")
    return F.binary_cross_entropy(out[HEAD_OUTPUTS[name]], target, reduction="none")


def _terminal_loss(name):
    def loss(out, batch):
        return _masked_mean(_binary_loss(out, name, getattr(batch, name)),
                            batch.has_roll.float(), batch.sample_weight)
    return loss


def _horizon_loss(out, batch):
    if "horizon_logits" in out:
        # 保持推理的条件概率和四个边际 BCE。直接在对数域累加互斥事件，避免 1 - sigmoid(大数) 舍入为零。
        raw = out["horizon_logits"]
        a, b, c, d = F.logsigmoid(raw).unbind(1)
        na, nb, nc, nd = F.logsigmoid(-raw).unbind(1)
        lost = na + b
        rest = na + nb
        near = torch.logaddexp(a, rest + c)
        later = torch.logaddexp(near, rest + nc + d)
        yes = torch.stack((a, lost, near, later), dim=1)
        no = torch.stack((na, torch.logaddexp(a, rest), torch.logaddexp(lost, rest + nc),
                          torch.logaddexp(lost, rest + nc + nd)), dim=1)
        loss = -(batch.horizon * yes + (1 - batch.horizon) * no).mean(1)
    else:
        loss = F.binary_cross_entropy(out[HEAD_OUTPUTS["horizon"]], batch.horizon, reduction="none").mean(1)
    return _masked_mean(loss, batch.has_horizon.float(), batch.sample_weight)


def _route_loss(out, batch):
    # 没有标签的行类号是 -1（输了的局、没聚类的牌表）：夹到 0，它们被掩码乘掉，不进损失。
    return _masked_mean(F.cross_entropy(out[HEAD_OUTPUTS["route"]], batch.route.clamp(min=0), reduction="none"),
                        batch.has_route.float(), batch.sample_weight)


_LOSSES = {"value": _value_loss, "policy": _policy_loss, "keep": _keep_loss, "belief": _belief_loss,
           "win_now": _terminal_loss("win_now"), "lose_soon": _terminal_loss("lose_soon"), "route": _route_loss,
           "horizon": _horizon_loss}
if set(_LOSSES) != set(ALL_HEADS):
    raise RuntimeError("batches.py: every head in the head-set table needs a loss")


def loss_of(model: Net, batch: Batch, weights: dict, numbers: bool = True) -> tuple[torch.Tensor, dict]:
    """各头的损失按权重相加。没有标签的决定不进对应那一项（掩码乘掉、分母只数有标签的）。
    模型的头集里没有的头、权重是 0 的头都不算；头名和输出名照头集表（heads.py）。回（总损失，各头没乘权重的损失）。
    numbers 为假时各头的损失回张量（已经 detach），调用方晚一点再读——fit 预取时这么用，主线程不用等这一步算完就能排
    下一步的核。"""
    raw = {}
    values = model(**batch.tensors, loss_logits=raw) if isinstance(model, Net) else model(**batch.tensors)
    names = model.output_names
    # 损失段固定单精度：输出在进损失前 .float()（floating 的才转，unseen 是 int64 不动）。今天没有 autocast，
    # .float() 对 fp32 张量原样返回、逐位一致；将来 forward 进 autocast 时这里就是损失段的退出点（§4 的约定）。
    out = {name: (values[i].float() if values[i].is_floating_point() else values[i]) for i, name in enumerate(names)}
    out.update((key, value.float()) for key, value in raw.items())
    value_logits = values[len(names)].float() if len(values) > len(names) else None   # 分布旗标开着时 forward 多回的
    losses = {}
    for name in ALL_HEADS:
        if HEAD_OUTPUTS[name] in out and weights.get(name, 0) > 0:
            losses[name] = _value_loss(out, batch, value_logits) if name == "value" else _LOSSES[name](out, batch)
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


def matchup_keys(s: S.Samples, games) -> np.ndarray:
    """层内 Brier 的分组键（int64，一组一个数）：我方原型 × 对方原型。先手不进键——那是层内 concordance
    （evaluation.matchup_strata）的口径，这里只要把「认对阵表」的阵间收益拿出口径。-1（不知道原型）偏成 0，
    原型号偏一位；只要分组唯一，键的数值没有语义。"""
    games = np.asarray(games, dtype=np.int64)
    width = len(s.arch_names) + 1
    return (s.mine_arch[games].astype(np.int64) + 1) * width + (s.their_arch[games].astype(np.int64) + 1)


def within_brier(prediction, outcome, keys) -> float:
    """层内 Brier（--select within 的选模口径，brier_within）：按阵分组，组内先算均方误差的均值，再对组取
    等权平均。等权是裁量：按组内决定数加权的话，一步加权后就逐位回到池化 Brier，分组白分。等权把「大阵的
    读数说了算」从口径里拿掉——阵间排得对（认对阵表）、阵内排不好的模型不再靠大阵的决定数拉低总读数，
    小阵的阵内误差等权计入。没有决定回 nan。"""
    prediction = np.asarray(prediction, dtype=np.float64)
    outcome = np.asarray(outcome, dtype=np.float64)
    if not len(prediction):
        return float("nan")
    squared = (prediction - outcome) ** 2
    keys = np.asarray(keys)
    order = np.argsort(keys, kind="stable")
    keys = keys[order]
    bounds = np.concatenate([[0], np.flatnonzero(keys[1:] != keys[:-1]) + 1, [len(keys)]])
    return float(np.mean([squared[order[lo:hi]].mean() for lo, hi in zip(bounds[:-1], bounds[1:])]))


def visit_rows(s: S.Samples, idx):
    """只取有选择、搜索实际访问过且没有拒答的决定，返回批内行号和合法动作的访问数。拒答过的决定（质量块的拒答、
    填充、退回旗标，见 Samples.refused）不从这里出目标：它的改进策略计数里没有真值的候选是 0，不是搜索的判断。"""
    for row in np.flatnonzero((s.kind[idx] == 1) & (s.label[idx] == -2) & (s.actions[idx] > 1) & ~s.refused(idx)):
        d = idx[row]
        visits = np.asarray(s.visits[d], dtype=np.float64)
        if visits.shape != (int(s.actions[d]),) or np.any(visits < 0):
            raise ValueError(f"invalid visits at decision {d}")
        if visits.sum() > 0:
            yield row, visits


def visit_score(logits, s: S.Samples, idx, unseen=None) -> dict:
    """访问分布交叉熵按决定等权。评估时按输入是否含未见卡分组，均匀基线只数合法动作。"""
    total, count = 0.0, 0
    groups = {"seen": [0, 0., 0.], "unseen": [0, 0., 0.]}
    for row, visits in visit_rows(s, idx):
        scores = np.asarray(logits[row, :len(visits)], dtype=np.float64)
        shifted = scores - scores.max()
        ce = np.log(np.exp(shifted).sum()) - shifted.dot(visits) / visits.sum()
        total += ce
        count += 1
        if unseen is not None:
            group = groups["unseen" if unseen[row] else "seen"]
            group[0] += 1
            group[1] += ce
            group[2] += np.log(len(visits))
    result = {"visit_count": count, "visit_ce": float(total / count) if count else None}
    if unseen is not None:
        result["visits by exposure"] = {
            name: {"decisions": n, "visit_ce": float(loss / n) if n else None,
                   "uniform_ce": float(base / n) if n else None}
            for name, (n, loss, base) in groups.items()}
    return result


def agreement_rows(logits, s: S.Samples, idx, mask) -> dict:
    """策略在一个子集上的吻合率：逐个决定比网络挑的和老师标的是不是同一个动作。"""
    chosen = np.asarray(mask, dtype=bool)
    if not chosen.any():
        return {"agreement": float("nan"), "decisions": 0}
    picked = logits[chosen].argmax(1)
    return {"agreement": float((picked == s.label[idx][chosen]).mean()), "decisions": int(chosen.sum())}


def mulligan_row(keep, s: S.Samples, idx, mask) -> dict:
    """换牌：整手留对的比例和每一张留对的比例。"""
    chosen = np.asarray(mask, dtype=bool) & keep_rows(s, idx)
    if not chosen.any():
        return {"exact": float("nan"), "per card": float("nan"), "decisions": 0}
    rows = np.arange(HAND_ROWS)
    in_hand = rows[None, :] < s.hand[idx][chosen][:, None]
    truth = ((s.label[idx][chosen][:, None] >> rows[None, :]) & 1).astype(bool)
    same = (keep[chosen] > 0) == truth
    return {"exact": float((same | ~in_hand).all(1).mean()), "per card": float(same[in_hand].mean()) if in_hand.any() else float("nan"),
            "decisions": int(chosen.sum())}


def horizon_score(prediction, s, t, idx):
    """四个终局窗口在可判定样本上的均方误差。"""
    values, valid = (t.horizon, t.has_horizon) if t.horizon is not None else horizon_targets(s)
    rows = valid[idx]
    brier = ((prediction[rows] - values[idx[rows]]) ** 2).mean(axis=0).tolist() if rows.any() else [None] * 4
    return {"brier": brier, "decisions": int(rows.sum())}


@torch.no_grad()
def score(model: Net, s: S.Samples, kinds: np.ndarray, idx, device, batch: int = 512, t: Targets | None = None) -> dict:
    """留出（或训练）决定上的读数，每一轮末打一行，选模口径由 --select 指定：
    Brier 和对数损失、吻合率（总体、分阶段）、换牌整手留对的比例、辅助头的读数（有那个头才出）。"""
    t = t if t is not None else targets(s)
    idx = np.asarray(idx, dtype=np.int64)
    p = predict(model, s, kinds, idx, device, batch, t)
    out = {}
    if "value" in p:
        known = t.has_outcome[idx]
        out["brier"] = float(((p["value"][known] - t.outcome[idx][known]) ** 2).mean()) if known.any() else float("nan")
        out["log loss"] = log_loss(p["value"][known], t.outcome[idx][known]) if known.any() else float("nan")
        # 层内 Brier（--select within 的选模口径；pooled 口径照旧并排着，history 里两个都看得到）。
        out["brier_within"] = within_brier(p["value"][known], t.outcome[idx][known],
                                           matchup_keys(s, s.game[idx][known]))
    if "logits" in p:
        plain = policy_rows(s, idx)
        out.update(agreement_rows(p["logits"], s, idx, plain))
        out.update(visit_score(p["logits"], s, idx))
        for phase, name in PHASES.items():
            out[name] = agreement_rows(p["logits"], s, idx, plain & (s.phase[idx] == phase))
    if "keep" in p:
        out["mulligan"] = mulligan_row(p["keep"], s, idx, (s.label[idx] >= 0) & is_mulligan(s, idx))
    for name in ("win_now", "lose_soon"):
        if name in p:
            has = t.has_roll[idx]
            out[name] = {"brier": float(((p[name][has] - getattr(t, name)[idx][has]) ** 2).mean()) if has.any() else float("nan"),
                         "decisions": int(has.sum())}
    if "horizon" in p:
        out["horizon"] = horizon_score(p["horizon"], s, t, idx)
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
    if "brier_within" in result:
        parts.append(f"within {result['brier_within']:.4f}")
    if result.get("visit_count"):
        parts.append(f"visit CE {result['visit_ce']:.4f} (n={result['visit_count']})")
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

# ---- 评估用的样本索引 -----------------------------------------------------------------------

def is_mulligan(s: S.Samples, idx) -> np.ndarray:
    """这些决定里哪些是换牌决定（种类 0；其余的种类是 1，普通决定）。"""
    return np.asarray(s.kind[idx]) == 0


def stage_of(s: S.Samples, idx) -> np.ndarray:
    """每个决定的阶段（0 到 3，照 STAGES 的次序）：换牌；然后按对局计数器的回合分 1–4、5–8、9 以后。"""
    turn = s.turn[idx].astype(np.int32)
    return np.where(is_mulligan(s, idx), 0, np.where(turn <= 4, 1, np.where(turn <= 8, 2, 3))).astype(np.int8)
