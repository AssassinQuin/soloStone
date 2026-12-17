"""训练器的命令行（只读样本文件，不碰引擎）。入口是 tools/train_league.py：

  python -I -B tools/train_league.py fit --samples <目录> --out <模型.onnx> [--extra <目录>] [--epochs 12] [--batch 256]
  python -I -B tools/train_league.py evaluate --model <模型.pt> --samples <目录>
  python -I -B tools/train_league.py parity --model <模型.pt> --dump <模拟器 --dump-model 写的文件>
  python -I -B tools/train_league.py winloss --run <一轮的目录> --seed <起始种子>
  python -I -B tools/train_league.py bench --sizes S,M,L --card-vocab <文件> --arch-vocab <文件> --out <目录> [--device cpu] [--batch 32,64] [--runs 200]

  fit        策略头学老师的答案，价值头学这一局的输赢，换牌头学老师留哪几张。--samples 里每第 n 局留出（--holdout），
             只用来量、不学；--extra 是另一批样本（对手座位的），全拿来学。每一轮末在留出的局上量吻合率和 Brier，
             吻合率最高的那一轮存下来：.pt 给训练器（卡牌身份嵌按卡牌 ID 存，原型嵌按原型名存），.onnx 给模拟器的
             评估器（词表写在它的元数据里），.json 是这些数字。
  evaluate   逐个决定比网络挑的和老师标的是不是同一个动作：总体、分阶段；Brier；每个座位的线统计（恩佐斯上场、出剑、激活几次）。
             样本里有 tag 带 owner-replay 的文件（负责人真实对局转出来的）时，另出「负责人吻合率」一行，只算那些文件的决定。
  parity     同一批局面：模拟器里 ONNX Runtime 算出来的，和这里的 torch、onnxruntime 算出来的对拍。
  winloss    这一轮里野猪术的每一局是怎么赢、怎么输的，按对手的原型分开数（winloss.py）。
  bench      每档规模（SIZES 的 (宽, 层数, 头数)）一个未训练的模型（torch.manual_seed(0)），export 出 ONNX，onnxruntime
             单线程（IntraOpNumThreads=1）量一次推理的耗时：单条（批 1）和批 32 / 64 的平均每条，预热 10 次、量 --runs 次
             取中位和均值；量的是 171 行的满形状。不读样本文件。

答案里的下标是合法清单里的下标，也就是动作块里的第几个动作：logits 与动作张量一一对齐，打分和交叉熵都直接按这个
下标 gather（动作行拼在 171 行状态之后、答案加 171 的旧写法随指针网络删掉了）。第 3 步只学 policy、keep、value
三头；win_now、lose_soon、belief、route 的标签第 7 步才接，损失里不出现。检查点按 ID 对齐：装载时给了现在的卡牌
词表（样本文件或 ONNX 元数据里的），两边都有的行照搬，新卡是小初值行、seen 是 0，检查点有而新词表没有的卡行留在
model.carried 里。指针网络之前的检查点（没有 route_classes）装载时就报错，不会错着读。
torch 和 onnxruntime 不在系统 Python 里，用训练用的虚拟环境。
"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import argparse
import json
import math
import sys
import time
from collections import defaultdict
from pathlib import Path

import numpy as np
import torch
import torch.nn.functional as F

from . import samples as S
from . import winloss
from . import model as M
from .model import INPUTS, OUTPUTS, HAND_ROWS, Net, export

STATE_ROWS = S.MAX_ROWS          # Observation.MaxRows：状态行补空到这个数
ACTION_ROWS = S.MAX_ACTIONS      # Observation.MaxActions：动作行补空到这个数
if (M.STATE_ROWS, M.ACTION_ROWS, M.HAND_OFFSET, M.DECK_SLOTS, M.CANDIDATE_START) != \
        (STATE_ROWS, ACTION_ROWS, S.FIXED_ROWS, 9, S.CANDIDATE_START):
    raise RuntimeError("model.py and samples.py disagree on the row layout")
PHASES = {2: "ordinary", 3: "discard", 4: "feed", 5: "setup", 6: "loop"}
DEFAULT_WEIGHTS = {1: 1.0, 2: 1.0, 3: 2.0, 4: 2.0, 5: 2.0, 6: 2.0}
HEADS = ("label", "phase", "mulligan", "hand", "outcome", "has_outcome")


def deck_profiles(mine: np.ndarray, candidate_decks, arch_profiles: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """一个决定的 deck_num [9, 52] 和 deck_valid [9]：第 0 份是我的牌表的画像（永远有效），1–8 份按候选行次序
    取候选行的原型的画像；不是候选的行全 0 且 deck_valid 为 0。"""
    decks = np.zeros((9, S.PROFILE_LEN), dtype=np.float32)
    valid = np.zeros(9, dtype=np.float32)
    decks[0], valid[0] = mine, 1.0
    for j, deck in enumerate(list(candidate_decks)[:8]):
        if deck >= 0:
            decks[1 + j] = arch_profiles[int(deck)]
            valid[1 + j] = 1.0
    return decks, valid


class Batch:
    """一批决定：状态行补到 STATE_ROWS、动作行补到 ACTION_ROWS、卡组画像 9 份，已经送到设备上。
    logits 与动作张量一一对齐，答案（合法清单里的下标）就是动作块里的下标，不再有状态 171 行的偏移；
    action_mask 就是动作段的 is_action，策略的损失在它上面对不上就掩掉。valid 照模拟器的摆法：
    候选行没有原型（deck 是 -1）时也是 0，网络不读那一行。"""

    def __init__(self, s: S.Samples, kinds: np.ndarray, idx: np.ndarray, device):
        size = len(idx)
        card = np.full((size, STATE_ROWS), -1, dtype=np.int64)
        card2 = np.full((size, STATE_ROWS), -1, dtype=np.int64)
        deck = np.full((size, STATE_ROWS), -1, dtype=np.int64)
        num = np.zeros((size, STATE_ROWS, S.WIDTH), dtype=np.float32)
        kind = np.zeros((size, STATE_ROWS), dtype=np.int64)
        valid = np.zeros((size, STATE_ROWS), dtype=np.float32)
        a_card = np.full((size, ACTION_ROWS), -1, dtype=np.int64)
        a_card2 = np.full((size, ACTION_ROWS), -1, dtype=np.int64)
        a_num = np.zeros((size, ACTION_ROWS, S.WIDTH), dtype=np.float32)
        a_valid = np.zeros((size, ACTION_ROWS), dtype=np.float32)
        action = np.zeros((size, ACTION_ROWS), dtype=np.float32)
        deck_num = np.zeros((size, 9, S.PROFILE_LEN), dtype=np.float32)
        deck_valid = np.zeros((size, 9), dtype=np.float32)
        state_lengths, action_lengths = s.lengths(), s.action_lengths()
        for i, d in enumerate(idx):
            n = min(int(state_lengths[d]), STATE_ROWS)
            a = s.start[d]
            card[i, :n] = s.card[a:a + n]
            card2[i, :n] = s.card2[a:a + n]
            deck[i, :n] = s.deck[a:a + n]
            num[i, :n] = s.num[a:a + n]
            kind[i, :n] = kinds[a:a + n]
            valid[i, :n] = 1
            m = min(int(action_lengths[d]), ACTION_ROWS)
            if m:
                p = s.astart[d]
                a_card[i, :m] = s.acard[p:p + m]
                a_card2[i, :m] = s.acard2[p:p + m]
                a_num[i, :m] = s.anum[p:p + m]
                a_valid[i, :m] = 1
                action[i, :m] = 1
            deck_num[i], deck_valid[i] = deck_profiles(
                s.mine_profile[s.game[d]], s.deck[a:a + n][kinds[a:a + n] == S.CANDIDATE_KIND][:8], s.arch_profiles)
        empty_candidates = (kind == S.CANDIDATE_KIND) & (deck < 0)
        valid[empty_candidates] = 0
        self.tensors = dict(card=torch.from_numpy(card), card2=torch.from_numpy(card2), deck=torch.from_numpy(deck),
                            num=torch.from_numpy(num), kind=torch.from_numpy(kind), valid=torch.from_numpy(valid),
                            a_card=torch.from_numpy(a_card), a_card2=torch.from_numpy(a_card2), a_num=torch.from_numpy(a_num),
                            a_valid=torch.from_numpy(a_valid), is_action=torch.from_numpy(action),
                            deck_num=torch.from_numpy(deck_num), deck_valid=torch.from_numpy(deck_valid))
        outcome = s.outcome()[idx]
        self.label = torch.from_numpy(s.label[idx])
        self.phase = torch.from_numpy(s.phase[idx].astype(np.int64))
        self.mulligan = torch.from_numpy((s.kind[idx] == 0).astype(np.float32))
        self.hand = torch.from_numpy(s.hand[idx].astype(np.int64))
        self.outcome = torch.from_numpy(np.nan_to_num(outcome, nan=0.0))
        self.has_outcome = torch.from_numpy(np.isfinite(outcome))
        self.tensors = {key: value.to(device) for key, value in self.tensors.items()}
        # 策略的掩码就是动作段的 is_action：logits 与动作行一一对齐，不再拼状态 171 行。
        self.action_mask = self.tensors["is_action"]
        for name in HEADS:
            setattr(self, name, getattr(self, name).to(device))


def iterate(s: S.Samples, kinds: np.ndarray, idx: np.ndarray, batch: int, device):
    for at in range(0, len(idx), batch):
        yield Batch(s, kinds, idx[at:at + batch], device)


def usable(s: S.Samples) -> np.ndarray:
    """能进网络的决定：状态行不超过 STATE_ROWS、动作不超过 ACTION_ROWS；换牌的都行，其余的至少要有一个动作。"""
    return np.nonzero((s.lengths() <= STATE_ROWS) & (s.action_lengths() <= ACTION_ROWS)
                      & ((s.kind == 0) | (s.actions > 0)))[0]


def training_cards(s: S.Samples, idx: np.ndarray) -> torch.Tensor:
    """要学的那几个决定的行上出现过的卡（状态行的 card/card2 和动作行的 acard/acard2）：
    模型见过哪些卡，只按要学的决定算，留出的局不算。"""
    chosen = np.zeros(s.decisions, dtype=bool)
    chosen[idx] = True
    state_rows = chosen[np.repeat(np.arange(s.decisions), s.lengths())]
    action_rows = chosen[np.repeat(np.arange(s.decisions), s.action_lengths())]
    return torch.from_numpy(np.concatenate([s.card[state_rows], s.card2[state_rows],
                                            s.acard[action_rows], s.acard2[action_rows]]).astype(np.int64))


def loss_of(model: Net, batch: Batch, weights: torch.Tensor) -> tuple[torch.Tensor, dict]:
    # 第 3 步只学 policy、keep、value 三头：win_now、lose_soon、belief、route 的标签第 7 步才接，损失里不出现。
    logits, value, _, _, keep, _, _, _ = model(**batch.tensors)
    labelled = batch.label >= 0
    plain = labelled & (batch.mulligan == 0)
    scores = F.log_softmax(logits.masked_fill(batch.action_mask == 0, -1.0e9), dim=1)
    chosen = scores.gather(1, batch.label.clamp(min=0).long().unsqueeze(1)).squeeze(1)   # 答案就是动作块里的下标（label 列是 int32，gather 要 int64）
    w = weights[batch.phase] * plain
    policy = (-chosen * w).sum() / w.sum().clamp(min=1)
    rows = torch.arange(HAND_ROWS, device=keep.device)
    in_hand = (rows[None, :] < batch.hand[:, None]).float()
    target = ((batch.label[:, None] >> rows[None, :]) & 1).float() * in_hand
    mask = in_hand * batch.mulligan[:, None] * labelled[:, None]
    keep_loss = (F.binary_cross_entropy_with_logits(keep, target, reduction="none") * mask).sum() / mask.sum().clamp(min=1)
    value_loss = (F.binary_cross_entropy(value, batch.outcome, reduction="none") * batch.has_outcome.float()).sum()
    value_loss = value_loss / batch.has_outcome.float().sum().clamp(min=1)
    return policy + 0.5 * keep_loss + 0.5 * value_loss, dict(policy=policy.item(), keep=keep_loss.item(), value=value_loss.item())


@torch.no_grad()
def score(model: Net, s: S.Samples, kinds: np.ndarray, idx: np.ndarray, device, batch: int = 512) -> dict:
    """吻合率（总体、分阶段）、换牌整手留对的比例、Brier。只在带着答案的普通决定上比动作。"""
    hit = defaultdict(int)
    total = defaultdict(int)
    keep_hit = keep_total = keep_cards = keep_cards_total = 0
    brier = count = 0.0
    for part in iterate(s, kinds, idx, batch, device):
        logits, value, _, _, keep, _, _, _ = model(**part.tensors)
        picked = logits.argmax(1)                    # logits 与动作行一一对齐：argmax 就是动作块里的下标
        same = (picked == part.label) & (part.label >= 0)
        plain = (part.mulligan == 0) & (part.label >= 0)
        for phase in PHASES:
            chosen = plain & (part.phase == phase)
            hit[phase] += int((same & chosen).sum())
            total[phase] += int(chosen.sum())
        hit[0] += int((same & plain).sum())
        total[0] += int(plain.sum())
        rows = torch.arange(HAND_ROWS, device=keep.device)
        in_hand = (rows[None, :] < part.hand[:, None]).float()
        predicted = ((keep > 0).float() * in_hand).long()
        truth = ((part.label[:, None] >> rows[None, :]) & 1).long() * in_hand.long()
        mulligan = (part.mulligan == 1) & (part.label >= 0)
        keep_hit += int(((predicted == truth).all(1) & mulligan).sum())
        keep_total += int(mulligan.sum())
        keep_cards += int((((predicted == truth).float() * in_hand) * mulligan[:, None]).sum())
        keep_cards_total += int((in_hand * mulligan[:, None]).sum())
        known = part.has_outcome
        brier += float(((value - part.outcome) ** 2 * known.float()).sum())
        count += float(known.float().sum())
    out = {"decisions": total[0], "agreement": hit[0] / total[0] if total[0] else float("nan")}
    for phase, name in PHASES.items():
        out[name] = {"agreement": hit[phase] / total[phase] if total[phase] else float("nan"), "decisions": total[phase]}
    out["mulligan"] = {"exact": keep_hit / keep_total if keep_total else float("nan"),
                       "per card": keep_cards / keep_cards_total if keep_cards_total else float("nan"), "decisions": keep_total}
    out["brier"] = brier / count if count else float("nan")
    return out


def seat_games(s: S.Samples, seat: int) -> np.ndarray:
    """这个座位做过决定的局。"""
    return np.unique(s.game[s.seat == seat])


def line_stats(s: S.Samples, games: np.ndarray, seat: int) -> dict:
    """一个座位在一些局里的线统计：恩佐斯上过场、出过剑的局各占多少，平均激活几次，第一次激活在第几回合。"""
    games = np.asarray(games, dtype=np.int64)
    if len(games) == 0:
        return {"games": 0}
    stats = s.stats[games]
    finished = s.finished[games] == 1
    mine = np.isin(s.game, games) & (s.seat == seat)
    # 策略报过胜率的（网络策略）才量：它只在退回贪心时不报。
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
        "fell back to greedy": fallback,
    }


def load_model(path: Path, device, card_ids=None, arch_names=None) -> Net:
    """读检查点。card_ids / arch_names 给了就按卡牌 ID、按原型名对齐：两边都有的行照搬，新卡和原型是网络自己的
    小初值行（seen 是 0），检查点有而新词表没有的卡行留在 model.carried、原型行留在 model.carried_arch 里。
    不给就按存盘时的词表原样读。指针网络之前的检查点（没有 route_classes）在这里就报错，不会错着读。"""
    saved = torch.load(path, map_location=device, weights_only=False)
    saved_ids = saved.get("card_ids")
    if saved_ids is None:
        raise ValueError(f"{path}: the checkpoint carries no card IDs (it was saved before format 3); it cannot be loaded by ID")
    if "route_classes" not in saved:
        raise ValueError(f"{path}: the checkpoint has no route_classes (it predates the pointer network and cannot be loaded)")
    saved_arch = saved.get("arch_names")
    # kinds 不再存进检查点：种类嵌入的行数是模型自己的常数（18），fit 和装载都吃 Net 的默认值。
    sizes = dict(dim=saved["dim"], heads=saved["heads"], layers=saved["layers"],
                 profiles=saved.get("profiles", S.PROFILE_LEN), route_classes=saved["route_classes"])
    if card_ids is None:
        if arch_names is not None and saved_arch is not None and list(arch_names) != list(saved_arch):
            raise ValueError(f"{path}: the archetype names differ from the checkpoint's and no card vocabulary was given to align by")
        model = Net(saved["vocab"], decks=saved["decks"], **sizes).to(device)
        model.load_state_dict(saved["state"])
        model.carried, model.carried_arch = {}, {}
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
        model.carried = {cid: old.card.weight[i].detach().cpu().clone()
                         for cid, i in sorted(rows.items()) if cid not in have}
        if align_arch and saved_arch is not None:
            seats = {name: k for k, name in enumerate(saved_arch)}
            held = set(arch_names)
            for j, name in enumerate(arch_names):
                k = seats.get(name)
                if k is not None:
                    model.deck.weight[j].copy_(old.deck.weight[k])
            model.carried_arch = {name: old.deck.weight[k].detach().cpu().clone()
                                  for name, k in sorted(seats.items()) if name not in held}
    # 其余张量按存盘的原样进来；卡牌表、原型表和 seen 用上面按 ID / 名字对齐过的。
    state = dict(saved["state"])
    state["card.weight"] = model.card.weight.detach().clone()
    state["deck.weight"] = model.deck.weight.detach().clone() if align_arch and saved_arch is not None else saved["state"]["deck.weight"]
    state["seen"] = model.seen.detach().clone()
    model.load_state_dict(state)
    return model.eval()


def fit(args) -> int:
    device = torch.device(args.device)
    started = time.time()
    base = S.files_in(Path(args.samples))
    extra = S.files_in(Path(args.extra)) if args.extra else []
    s = S.load(base + extra, seats=[int(x) for x in args.seats] if args.seats else None)
    kinds = s.row_kinds()
    # 留出的局只从 --samples 里取，均匀撒开；--extra 的局全都学。
    base_games = np.nonzero(s.source < len(base))[0]
    hold = base_games[np.arange(len(base_games)) % args.holdout == args.holdout - 1]
    all_idx = usable(s)
    in_hold = np.isin(s.game[all_idx], hold)
    train_idx, hold_idx = all_idx[~in_hold], all_idx[in_hold]
    print(f"samples: {s.decisions} decisions in {len(s.winner)} games ({len(train_idx)} to train on, {len(hold_idx)} held out of {len(hold)} games,"
          f" {len(all_idx)} of {s.decisions} fit the network), vocabulary {len(s.vocab)} cards, {len(s.arch_names)} archetypes;"
          f" loaded in {time.time() - started:.1f} s", flush=True)
    model = Net(len(s.vocab), dim=args.dim, heads=args.heads, layers=args.layers, decks=max(1, len(s.arch_names))).to(device)
    model.mark_seen(training_cards(s, train_idx))
    weights = torch.ones(8, device=device)
    for phase, weight in args.weights.items():
        weights[phase] = weight
    optimiser = torch.optim.AdamW(model.parameters(), lr=args.lr, weight_decay=0.01)
    steps = math.ceil(len(train_idx) / args.batch) * args.epochs
    schedule = torch.optim.lr_scheduler.CosineAnnealingLR(optimiser, steps)
    labelled = float((s.label[train_idx] >= 0).mean())
    print(f"model: {sum(p.numel() for p in model.parameters()):,} parameters on {device}; {labelled:.1%} of the training decisions carry an answer;"
          f" {int(model.seen.sum())} cards seen", flush=True)
    best, best_state, best_epoch = None, None, 0
    for epoch in range(1, args.epochs + 1):
        model.train()
        order = np.random.default_rng(args.seed + epoch).permutation(train_idx)
        totals, parts = 0.0, defaultdict(float)
        clock = time.time()
        step = 0
        for step, batch in enumerate(iterate(s, kinds, order, args.batch, device), 1):
            loss, each = loss_of(model, batch, weights)
            optimiser.zero_grad()
            loss.backward()
            torch.nn.utils.clip_grad_norm_(model.parameters(), 1.0)
            optimiser.step()
            schedule.step()
            totals += loss.item()
            for key, value in each.items():
                parts[key] += value
        model.eval()
        result = score(model, s, kinds, hold_idx, device)
        result["line"] = {f"seat {seat}": line_stats(s, np.intersect1d(hold, seat_games(s, seat)), int(seat)) for seat in np.unique(s.seat)}
        print(f"epoch {epoch}: loss {totals / max(1, step):.4f}"
              f" (policy {parts['policy'] / step:.4f}, keep {parts['keep'] / step:.4f}, value {parts['value'] / step:.4f});"
              f" held out: agreement {result['agreement']:.3f}, mulligan exact {result['mulligan']['exact']:.3f}, brier {result['brier']:.3f};"
              f" by phase " + " ".join(f"{name} {result[name]['agreement']:.3f}" for name in PHASES.values())
              + f"; {time.time() - clock:.1f} s", flush=True)
        if best is None or result["agreement"] > best["agreement"]:
            best, best_epoch = result, epoch
            best_state = {key: value.detach().cpu().clone() for key, value in model.state_dict().items()}
    model.load_state_dict(best_state)
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    # 检查点按 ID 存：card_ids 是卡牌身份嵌入和 seen 的行次序，arch_names 是原型嵌入的行次序（存成 ID→行、名字→行）。
    torch.save({"state": model.state_dict(), "card_ids": list(s.vocab), "arch_names": list(s.arch_names),
                "vocab": len(s.vocab), "decks": max(1, len(s.arch_names)), "profiles": S.PROFILE_LEN,
                "route_classes": M.ROUTE_CLASSES,
                "dim": args.dim, "heads": args.heads, "layers": args.layers}, out.with_suffix(".pt"))
    export(model, out, card_vocab=s.vocab, arch_vocab=s.arch_names)
    summary = {"model": str(out), "samples": str(args.samples), "extra": args.extra, "best epoch": best_epoch, "epochs": args.epochs,
               "trained on": len(train_idx), "held out": len(hold_idx), "games": len(s.winner), "held-out result": best,
               "seconds": round(time.time() - started, 1)}
    out.with_suffix(".json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print("RESULT " + json.dumps(summary, ensure_ascii=False))
    return 0


def owner_sources(tag: str) -> list[int]:
    """tag 带 owner-replay 的文件（负责人真实对局转出来的样本）在 load 顺序里的序号；没有就空表。"""
    return [i for i, part in enumerate(tag.split("; ")) if "owner-replay" in part]


def evaluate(args) -> int:
    device = torch.device(args.device)
    s = S.load(S.files_in(Path(args.samples)), seats=[int(x) for x in args.seats] if args.seats else None)
    # 模型按现在的卡牌词表、原型名对齐装载：样本文件的词表和检查点的不同就重排，新卡是小初值行。
    model = load_model(Path(args.model), device, card_ids=s.vocab, arch_names=s.arch_names)
    idx = usable(s)
    result = score(model, s, s.row_kinds(), idx, device)
    result["decisions that fit the network"] = len(idx) / s.decisions
    result["line"] = {f"seat {seat}": line_stats(s, seat_games(s, int(seat)), int(seat)) for seat in np.unique(s.seat)}
    # 负责人真实对局的文件（tag 带 owner-replay，ReplaySamples 转出来的）单独一行吻合率：模型的镜子是负责人，
    # 不是模拟器里的老师。没有这样的文件就不出这一行。
    owners = owner_sources(s.tag)
    if owners:
        owner_idx = idx[np.isin(s.source[s.game], owners)[idx]]
        owner = score(model, s, s.row_kinds(), owner_idx, device)
        result["owner agreement"] = {"agreement": owner["agreement"], "decisions": len(owner_idx)}
        print(f"负责人吻合率 {owner['agreement']:.3f}（{len(owner_idx)} 个决定）")
    print("RESULT " + json.dumps(result, ensure_ascii=False, indent=1))
    return 0


def parity(args) -> int:
    """模拟器的输出对 torch 和 onnxruntime：逐个决定比每一个输出。
    模拟器那边一行一个 JSON（--dump-model 写的），键是 C# 的写法：Card、Card2、Deck、Num、Hand、Mine、Theirs、
    Counts 是状态行，ActionCard、ActionCard2、ActionNum 是动作张量（动作数 = ActionCard 的长度；两个 num 都是
    每行 16 个数挨着），DeckProfiles、DeckValid 是卡组画像；模型输出 logits 是动作段的分（长度 = 动作数，
    与动作行一一对齐，不再有 171 偏移）、value、win_now、lose_soon、keep、belief、route。unseen 不在 dump 里：
    它只在 onnxruntime 对 torch 这一步比。"""
    import onnxruntime

    device = torch.device(args.device)
    session = onnxruntime.InferenceSession(str(Path(args.model).with_suffix(".onnx")), providers=["CPUExecutionProvider"])
    # 导出的模型自带词表（元数据）：torch 这一侧按它对齐装载，两边吃的是同一套卡牌序号。
    meta = session.get_modelmeta().custom_metadata_map
    card_ids = meta["card_vocab"].split("\n") if meta.get("card_vocab") else None
    arch_names = meta["arch_vocab"].split("\n") if meta.get("arch_vocab") else None
    model = load_model(Path(args.model), device, card_ids=card_ids, arch_names=arch_names)
    worst = defaultdict(float)
    records = 0
    for line in Path(args.dump).read_text(encoding="utf-8").splitlines():
        if not line.startswith("{"):
            continue
        record = json.loads(line)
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
        card[0, :n] = record["Card"]
        card2[0, :n] = record["Card2"]
        deck[0, :n] = record["Deck"]
        num[0, :n] = np.array(record["Num"], dtype=np.float32).reshape(n, S.WIDTH)
        # 补的空行照模拟器的摆法：没有卡是 -1，种类 0；候选行没有原型（deck 是 -1）时 valid 也是 0。
        kind[0, :n] = S.row_kinds(np.arange(n), hand, mine, theirs, counts)
        valid[0, :n] = 1
        valid[0, :n][(kind[0, :n] == S.CANDIDATE_KIND) & (deck[0, :n] < 0)] = 0
        if actions:
            a_card[0, :actions] = record["ActionCard"]
            a_card2[0, :actions] = record["ActionCard2"]
            a_num[0, :actions] = np.array(record["ActionNum"], dtype=np.float32).reshape(actions, S.WIDTH)
            a_valid[0, :actions] = 1
            action[0, :actions] = 1
        # 卡组画像 dump 里带着；万一缺了按全 0 补（C# 那一侧喂的也得是同一份，两边才吃的是同一个输入）。
        deck_num = np.array(record.get("DeckProfiles", np.zeros((9, S.PROFILE_LEN))), dtype=np.float32).reshape(1, 9, S.PROFILE_LEN)
        deck_valid = np.array(record.get("DeckValid", np.zeros(9)), dtype=np.float32).reshape(1, 9)
        arrays = dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid,
                      a_card=a_card, a_card2=a_card2, a_num=a_num, a_valid=a_valid, is_action=action,
                      deck_num=deck_num, deck_valid=deck_valid)
        tensors = {key: torch.from_numpy(value) for key, value in arrays.items()}
        with torch.no_grad():
            logits, value, win_now, lose_soon, keep, belief, route, unseen = model(**tensors)
        ort = session.run(list(OUTPUTS), dict(zip(INPUTS, (card, card2, deck, num, kind, valid, a_card, a_card2,
                                                           a_num, a_valid, action, deck_num, deck_valid))))
        torch_logits, torch_keep = logits.numpy()[0], keep.numpy()[0]
        held = min(hand, HAND_ROWS)                 # 换牌的分只有手牌那几行有意义
        if actions:
            worst["logits torch against the simulator"] = max(worst["logits torch against the simulator"],
                                                              float(np.abs(torch_logits[:actions] - record["logits"]).max()))
        worst["value torch against the simulator"] = max(worst["value torch against the simulator"], abs(float(value) - record["value"]))
        worst["win now torch against the simulator"] = max(worst["win now torch against the simulator"], abs(float(win_now) - record["win_now"]))
        worst["lose soon torch against the simulator"] = max(worst["lose soon torch against the simulator"], abs(float(lose_soon) - record["lose_soon"]))
        worst["keep torch against the simulator"] = max(worst["keep torch against the simulator"], float(np.abs(torch_keep[:held] - record["keep"][:held]).max()) if held else 0.0)
        worst["belief torch against the simulator"] = max(worst["belief torch against the simulator"],
                                                          float(np.abs(belief.numpy()[0] - np.asarray(record["belief"], dtype=np.float32)).max()))
        worst["route torch against the simulator"] = max(worst["route torch against the simulator"],
                                                         float(np.abs(route.numpy()[0] - np.asarray(record["route"], dtype=np.float32)).max()))
        worst["logits onnx against torch"] = max(worst["logits onnx against torch"], float(np.abs(ort[0][0] - torch_logits).max()))
        worst["value onnx against torch"] = max(worst["value onnx against torch"], abs(float(ort[1][0]) - float(value)))
        worst["win now onnx against torch"] = max(worst["win now onnx against torch"], abs(float(ort[2][0]) - float(win_now)))
        worst["lose soon onnx against torch"] = max(worst["lose soon onnx against torch"], abs(float(ort[3][0]) - float(lose_soon)))
        worst["keep onnx against torch"] = max(worst["keep onnx against torch"], float(np.abs(ort[4][0] - torch_keep).max()))
        worst["belief onnx against torch"] = max(worst["belief onnx against torch"], float(np.abs(ort[5][0] - belief.numpy()[0]).max()))
        worst["route onnx against torch"] = max(worst["route onnx against torch"], float(np.abs(ort[6][0] - route.numpy()[0]).max()))
        worst["unseen onnx against torch"] += int(int(ort[7][0]) != int(unseen))
        records += 1
    ok = records > 0 and max(value for key, value in worst.items() if "unseen" not in key) < 1e-4 and worst["unseen onnx against torch"] == 0
    print("RESULT " + json.dumps({"decisions": records, "worst differences": dict(worst), "ok": ok}))
    return 0 if ok else 1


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
    """预热 10 次后量 runs 次 session.run（8 个输出一次全拿）：返回（中位、均值），秒。"""
    for _ in range(10):
        session.run(None, feeds)
    times = []
    for _ in range(runs):
        at = time.perf_counter()
        session.run(None, feeds)
        times.append(time.perf_counter() - at)
    return float(np.median(times)), float(np.mean(times))


def bench(args) -> int:
    """三个规模的时延基准（不读样本文件）：每档一个未训练的模型（torch.manual_seed(0)），export 出带词表元数据的
    ONNX，onnxruntime 单线程（IntraOpNumThreads=1，和调研口径一致）量一次推理：单条（批 1）和批 32 / 64 的平均
    每条，预热 10 次、量 --runs 次取中位和均值。每档一行表，最后 RESULT 一行 JSON。"""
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


def weights(text: str) -> dict:
    out = dict(DEFAULT_WEIGHTS)
    for item in text.split(","):
        if item.strip():
            phase, weight = item.split("=")
            out[int(phase)] = float(weight)
    return out


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="train the Boarlock advisor's policy from simulator samples")
    commands = parser.add_subparsers(dest="command", required=True)
    run = commands.add_parser("fit")
    run.add_argument("--samples", required=True)
    run.add_argument("--extra", help="more sample files (the other seats'); every game in them is trained on")
    run.add_argument("--out", required=True)
    run.add_argument("--seats", nargs="*", help="only these seats' decisions (1, 2); default both")
    run.add_argument("--epochs", type=int, default=12)
    run.add_argument("--batch", type=int, default=256)
    run.add_argument("--lr", type=float, default=5e-4)
    run.add_argument("--dim", type=int, default=64)
    run.add_argument("--heads", type=int, default=4)
    run.add_argument("--layers", type=int, default=2)
    run.add_argument("--weights", type=weights, default=dict(DEFAULT_WEIGHTS), help="per-phase weight, e.g. 3=2,6=3")
    run.add_argument("--holdout", type=int, default=10, help="every n-th game of --samples is held out")
    run.add_argument("--seed", type=int, default=1)
    run.add_argument("--device", default="cuda" if torch.cuda.is_available() else "cpu")
    run.set_defaults(work=fit)
    look = commands.add_parser("evaluate")
    look.add_argument("--model", required=True)
    look.add_argument("--samples", required=True)
    look.add_argument("--seats", nargs="*")
    look.add_argument("--device", default="cuda" if torch.cuda.is_available() else "cpu")
    look.set_defaults(work=evaluate)
    check = commands.add_parser("parity")
    check.add_argument("--model", required=True)
    check.add_argument("--dump", required=True)
    check.add_argument("--device", default="cpu")
    check.set_defaults(work=parity)
    how = commands.add_parser("winloss", help="how the Boarlock games of a simulator run were won and lost, by archetype")
    how.add_argument("--run", required=True, help="the run's directory: t-<i>.tsv and shard<i>of6-<seed>-seat<n>.ls2")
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
    return args.work(args)


if __name__ == "__main__":
    sys.exit(main())
