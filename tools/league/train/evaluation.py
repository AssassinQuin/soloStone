"""评估表：留出决定上的读数、基线、各头的报表、验收线和打印。"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import json
from collections import defaultdict
from pathlib import Path

import numpy as np
import torch

from . import batches as B
from . import model as M
from . import samples as S
from .batches import (PHASES, Targets, agreement_rows, is_mulligan, log_loss, mulligan_row, predict, stage_of,
                      targets)
from .heads import acceptance_eligible

STAGES = ("mulligan", "turns 1-4", "turns 5-8", "turn 9+")   # 阶段：换牌，然后按对局计数器的回合分三段
FEW = 200                        # 一组（一档）的局数不到这个数就不下结论，表里标出来
BASE_MIN_GAMES = 20              # 固定胜率基线：一组里训练的局不到这个数就退到粗一层的组
NAMES_FILE = Path(__file__).resolve().parents[3] / "facts" / "league" / "source" / "cards.zh.json"
MY_RESOURCE, THEIR_RESOURCE, MY_HERO, MY_WEAPON, THEIR_HERO, THEIR_WEAPON = 1, 2, 3, 5, 6, 8   # 固定块里的行号
# 身份消融列：表里的名字 → drop_identity 摘哪一段（对手候选身份 / 自己原型 / 两个都摘）。
ABLATIONS = {"without opponent identity": "opponent", "without own archetype": "own", "without both": "both"}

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

# ---- 评估表 ---------------------------------------------------------------------------------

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
        kind = B._take(kinds, start, state, B.STATE_ROWS, -1)
        attack = B._take(s.num[:, 3], start, state, B.STATE_ROWS, 0).astype(np.float64)
        health = B._take(s.num[:, 4], start, state, B.STATE_ROWS, 0).astype(np.float64)
        armor = B._take(s.num[:, 0], start, state, B.STATE_ROWS, 0).astype(np.float64)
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


def _pairwise_concordance(prediction, outcome) -> float:
    """一致性（Mann-Whitney U / AUC）：把预测胜率当分数，对每个「赢局预测值-输局预测值」配对，统计赢的高过输的占比（平手算半分）；
    分数随机的模型得 0.5。无赢或无输时无定义（NaN）。和 Brier 互补：Brier 看标定，这里只看排序能力。"""
    wins = prediction[outcome >= 0.5]
    losses = prediction[outcome < 0.5]
    if not len(wins) or not len(losses):
        return float("nan")
    order = np.argsort(prediction, kind="stable")
    ranks = np.empty(len(prediction), dtype=np.float64)
    ranks[order] = np.arange(1, len(prediction) + 1)
    u = float(ranks[outcome >= 0.5].sum()) - len(wins) * (len(wins) + 1) / 2
    return u / (len(wins) * len(losses))


def matchup_strata(s: S.Samples, games) -> np.ndarray:
    """每个决定所在的阵，合成一个键：我方原型名、对方原型名、我是否先手（层内评估只在同一个阵里配对）。"""
    games = np.asarray(games, dtype=np.int64)
    names = s.arch_names
    mine = [names[a] if 0 <= a < len(names) else "?" for a in s.mine_arch[games].tolist()]
    their = [names[a] if 0 <= a < len(names) else "?" for a in s.their_arch[games].tolist()]
    first = s.first[games] == s.record_seat()[games]
    return np.array([f"{a}|{b}|{int(f)}" for a, b, f in zip(mine, their, first)], dtype=object)


def within_matchup_concordance(prediction, outcome, strata) -> dict:
    """层内 concordance：只在同一个阵（我方原型 × 对方原型 × 先手）里配赢输对，各阵的 AUC 按配对数加权；没有赢输对的阵不进。
    池化的 pairwise concordance 绝大多数配对跨阵，对阵先验就排得对；这里 0.5 是「除了先验排不出任何东西」
    （同一副牌表在一个阵里，固定胜率基线是常数，读数正是 0.5）。回 concordance、配对数 pairs、有配对的阵数 matchups。"""
    prediction = np.asarray(prediction, dtype=np.float64)
    outcome = np.asarray(outcome, dtype=np.float64)
    strata = np.asarray(strata).astype(str)
    positive = outcome >= 0.5
    order = np.argsort(strata, kind="stable")
    keys = strata[order]
    bounds = np.concatenate([[0], np.flatnonzero(keys[1:] != keys[:-1]) + 1, [len(keys)]]) if len(keys) else [0, 0]
    concordance, pairs, matchups = 0.0, 0, 0
    for lo, hi in zip(bounds[:-1], bounds[1:]):
        rows = order[lo:hi]
        n = int(positive[rows].sum()) * int((~positive[rows]).sum())
        if n:
            concordance += auc(prediction[rows], positive[rows]) * n
            pairs += n
            matchups += 1
    return {"concordance": concordance / pairs if pairs else float("nan"), "pairs": pairs, "matchups": matchups}


@torch.no_grad()
def predict_without_identity(model, s: S.Samples, kinds: np.ndarray, idx, device, t: Targets, batch: int, which: str) -> np.ndarray:
    """去掉身份后的价值（消融列）：which 是 opponent、own 或 both，每个决定都摘；摘法是 drop_identity，
    和训练期的身份 dropout 同一个函数。"""
    model.eval()
    choose = {"opponent": (True, False), "own": (False, True), "both": (True, True)}[which]
    parts = []
    for part in B.prefetch(B.iterate(s, kinds, idx, batch, device, t), device):
        flags = [torch.full((len(part.idx), 1), flag, dtype=torch.bool, device=device) for flag in choose]
        out = dict(zip(model.output_names, model(**M.drop_identity(part.tensors, *flags))))
        parts.append(out["value"].float().cpu().numpy())
    return np.concatenate(parts)


def _value_scores(prediction, outcome, strata=None) -> dict:
    """一个来源在一组决定上的读数；给了阵（matchup_strata）就再加层内 concordance。"""
    if not len(prediction):
        return {"decisions": 0, "mean": float("nan"), "brier": float("nan"), "log loss": float("nan"),
                "pairwise concordance": float("nan"), "within-matchup concordance": float("nan")}
    scores = {"decisions": int(len(prediction)), "mean": float(prediction.mean()),
              "brier": float(((prediction - outcome) ** 2).mean()), "log loss": log_loss(prediction, outcome),
              "pairwise concordance": _pairwise_concordance(prediction, outcome)}
    if strata is not None:
        scores["within-matchup concordance"] = within_matchup_concordance(prediction, outcome, strata)["concordance"]
    return scores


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
        # 没有带信念标签的决定（真实对局转出的样本没有候选原型段）是合法的空表：all 置 None，打印器把 None 行跳过；
        # 回 {} 会撞上打印器的硬取键（2026-12-23 round-5 owner 评估踩过 KeyError）。
        return {"all": None, "by stage": {}, "by archetype": {}}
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


@torch.no_grad()
def _candidate_order(model, s, kinds, idx, device, t, batch, probability):
    """重排有信念标签的多候选输入并重跑模型，按原型身份对比两次预测。"""
    candidates = t.candidate[idx]
    valid = candidates >= 0
    take = t.has_belief[idx] & (valid.sum(1) > 1)
    if not take.any():
        return {"decisions": 0}

    idx, candidates, valid, probability = idx[take], candidates[take], valid[take], probability[take]
    seed = 0
    rng = np.random.default_rng(seed)
    positions = np.arange(M.MAX_CANDIDATES)
    state = slice(M.CANDIDATE_START, M.CANDIDATE_START + M.MAX_CANDIDATES)
    profiles = slice(1, M.MAX_CANDIDATES + 1)
    state_keys = ("card", "card2", "deck", "num", "kind", "valid")
    profile_keys = ("deck_num", "deck_valid")
    belief_head = model.output_names.index("belief")
    restored, top, first = [], [], []
    for part in B.prefetch(B.iterate(s, kinds, idx, batch, device, t), device):
        present = t.candidate[part.idx] >= 0
        order = np.tile(positions, (len(part.idx), 1))
        for row, mask in zip(order, present):
            slots = positions[mask]
            shuffled_slots = rng.permutation(slots)
            row[slots] = np.roll(slots, 1) if np.array_equal(slots, shuffled_slots) else shuffled_slots

        # 候选行和画像共用同一位置映射，原有空位保留，动作行和己方画像不动。
        reordered = torch.as_tensor(order, device=device)
        batch_rows = torch.arange(len(order), device=device)[:, None]
        for keys, slots in ((state_keys, state), (profile_keys, profiles)):
            for key in keys:
                data = part.tensors[key][:, slots]
                data[:] = data[batch_rows, reordered]

        shuffled = model(**part.tensors)[belief_head].float().cpu().numpy()
        restored.append(np.take_along_axis(shuffled, order.argsort(axis=1), axis=1))
        rows = np.arange(len(order))
        # 并列时让模型在当时的输入顺序里选，选完才还原行号。
        top.append(order[rows, shuffled.argmax(1)])
        first.append(order[rows, present.argmax(1)])

    rows = np.arange(len(idx))
    truth = candidates[rows, t.belief_row[idx]]
    original_top = candidates[rows, probability.argmax(1)]
    shuffled_top = candidates[rows, np.concatenate(top)]
    return {"decisions": len(idx), "seed": seed,
            "original top-1": float((original_top == truth).mean()),
            "shuffled top-1": float((shuffled_top == truth).mean()),
            "original first row top-1": float((candidates[rows, valid.argmax(1)] == truth).mean()),
            "shuffled first row top-1": float((candidates[rows, np.concatenate(first)] == truth).mean()),
            "changed predictions": int((original_top != shuffled_top).sum()),
            "max probability difference": float(np.abs(probability - np.concatenate(restored)).max())}


def _policy(p: dict, s: S.Samples, idx, stage) -> dict:
    """策略：和老师吻合的比例，分阶段、分 phase；换牌整手留对的比例。只在带着答案的普通决定上比动作。"""
    mulligan = B.keep_rows(s, idx)
    plain = B.policy_rows(s, idx)
    out = {"agreement": agreement_rows(p["logits"], s, idx, plain), "by stage": {}, "by phase": {}}
    out.update(B.visit_score(p["logits"], s, idx, unseen=p.get("unseen")))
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
    terminal、route、belief、policy、unseen）。value 的每一行另有 identity ablation（去掉身份后的读数，每个模型三列）；
    within matchup 是层内配对的配对数和阵数（早回合的配对很少，读数要连同配对数看）。"""
    idx = np.asarray(idx, dtype=np.int64)
    games, stage = s.game[idx], stage_of(s, idx)
    archetypes = np.array([s.arch_names[a] if 0 <= a < len(s.arch_names) else "unknown" for a in s.their_arch[games].tolist()], dtype=object)
    known, y = t.has_outcome[idx], t.outcome[idx]
    strata = matchup_strata(s, games)
    table = []
    for title, chosen in evaluation_groups(stage, archetypes):
        records = int(len(np.unique(games[chosen])))
        picked = chosen & known
        table.append({"name": title, "records": records, "few": records < FEW, "decisions": int(picked.sum()),
                      "actual": float(y[picked].mean()) if picked.any() else float("nan"),
                      "sources": {"constant 0.5": _value_scores(np.full(int(picked.sum()), 0.5), y[picked], strata[picked]),
                                  "fixed win rate": _value_scores(base[picked], y[picked], strata[picked])},
                      "identity ablation": {}})
    result = {"value": table, "models": [], "calibration": {}, "terminal": {}, "route": {}, "belief": {}, "policy": {}, "unseen": {},
              "within matchup": {}}
    for entry in models:
        label = entry["label"]
        p = predict(entry["model"], s, kinds, idx, device, batch, t)
        result["models"].append({"label": label, "head_set": entry["head_set"], "outputs": list(p)})
        if "value" in p:
            without = {name: predict_without_identity(entry["model"], s, kinds, idx, device, t, batch, which)
                       for name, which in ABLATIONS.items()}
            for row, (_, chosen) in zip(table, evaluation_groups(stage, archetypes)):
                picked = chosen & known
                row["sources"][label] = _value_scores(p["value"][picked], y[picked], strata[picked])
                row["identity ablation"][label] = {name: _value_scores(q[picked], y[picked], strata[picked])
                                                   for name, q in without.items()}
            result["within matchup"][label] = {
                "all decisions": within_matchup_concordance(p["value"][known], y[known], strata[known]),
                "by stage": {name: within_matchup_concordance(p["value"][chosen & known], y[chosen & known], strata[chosen & known])
                             for name, chosen in zip(STAGES, (stage == i for i in range(len(STAGES))))}}
            bins, ece = calibration(p["value"][known], y[known], games[known])
            by = {}
            for name in sorted(set(archetypes.tolist())):
                take = (archetypes == name) & known
                if take.any():
                    by[name] = dict(zip(("bins", "ece"), calibration(p["value"][take], y[take], games[take])))
            result["calibration"][label] = {"bins": bins, "ece": ece, "by archetype": by}
        result["terminal"][label] = {head: _terminal(p[head], getattr(t, head)[idx], t.has_roll[idx], controls[head])
                                     for head in ("win_now", "lose_soon") if head in p}
        if "horizon" in p:
            result.setdefault("horizon", {})[label] = B.horizon_score(p["horizon"], s, t, idx)
        if "route" in p and routes is not None:
            result["route"][label] = _route(p["route"], s, t, idx, stage, routes, names or {})
        if "belief" in p:
            result["belief"][label] = _belief(p["belief"], s, t, idx, stage, archetypes)
            result["belief"][label]["candidate order"] = _candidate_order(entry["model"], s, kinds, idx, device, t, batch, p["belief"])
        if "logits" in p:
            result["policy"][label] = _policy(p, s, idx, stage)
        result["unseen"][label] = _unseen(p["unseen"], archetypes)
    return result


def acceptance(result: dict) -> dict:
    """12-16 第 8 节的五条，给每个 v2 模型（包括摘了路线头的显式六头：头集表里带价值、终结、威胁的）算一遍过没过。
    第二条是分组的表本身：局数不足的组、比基线差的组各列出来，不判过没过（passed 是 None）；第五条要 V 和现状两个模型
    在同一张表里才有。"""
    out = {}
    labels = [model["label"] for model in result["models"]]
    sets = {model["label"]: model["head_set"] for model in result["models"]}
    by_name = {row["name"]: row for row in result["value"]}
    for label in labels:
        if not acceptance_eligible(sets[label]) or label not in result["calibration"]:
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
    if result["within matchup"]:
        # 层内配对：池化的 concordance 跨阵配对，对阵先验就排得对；这里只在同一个阵里配，读的是局面。配对数一并打出来。
        print("\nwithin-matchup concordance (层内配对): AUC over win/loss pairs inside one matchup"
              " (my archetype x opponent archetype x first); 0.5 = nothing ordered beyond the matchup prior")
        print(f"{'stage':<16}{'decisions':>9} " + "".join(f"{name:>{width - 1}} " for name in sources))
        for row in result["value"][:1 + len(STAGES)]:
            print(f"{row['name']:<16}{row['decisions']:>9} "
                  + "".join(cell(row["sources"].get(name), "within-matchup concordance") for name in sources))
        for label, part in result["within matchup"].items():
            print(f"within-matchup pairs {label}: " + ", ".join(f"{name} {row['pairs']} in {row['matchups']} matchups"
                                                                for name, row in [("all decisions", part["all decisions"]), *part["by stage"].items()]))
        short = {"without opponent identity": "no opp id", "without own archetype": "no own", "without both": "no both"}
        columns = [(label, name) for label in labels for name in ABLATIONS]
        wide = max(9, *(len(f"{label} {short[name]}") for label, name in columns)) + 2
        print("\nvalue without the identities (身份消融) by stage: Brier; the candidate rows / the own-deck row are removed the way"
              " training-time identity dropout removes them")
        print(f"{'stage':<16}{'decisions':>9} " + "".join(f"{f'{label} {short[name]}':>{wide - 1}} " for label, name in columns))
        for row in result["value"][:1 + len(STAGES)]:
            cells = [row["identity ablation"].get(label, {}).get(name) for label, name in columns]
            print(f"{row['name']:<16}{row['decisions']:>9} " + "".join((f"{_num(c['brier']):>{wide - 1}} " if c else " " * wide) for c in cells))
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
        order = belief["candidate order"]
        if order["decisions"]:
            print(f"  candidate order ({order['decisions']} multi-candidate decisions):"
                  f" top-1 {_pct(order['original top-1']).strip()} → {_pct(order['shuffled top-1']).strip()},"
                  f" always first {_pct(order['original first row top-1']).strip()} → {_pct(order['shuffled first row top-1']).strip()},"
                  f" {order['changed predictions']} changed predictions,"
                  f" max probability difference {order['max probability difference']:.3g}")
    for label, policy in result["policy"].items():
        if policy.get("visit_count"):
            print(f"{label} visit CE {policy['visit_ce']:.4f} (n={policy['visit_count']})")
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
