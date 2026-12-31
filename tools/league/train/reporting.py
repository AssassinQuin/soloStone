"""训练和独立评估共用的指标与语料分布报告。"""
import math

import numpy as np

from . import samples as S


def json_metrics(value):
    """只有输出时才把无定义的指标写成 null。无穷值让严格 JSON 编码报错。"""
    if isinstance(value, dict):
        return {k: json_metrics(v) for k, v in value.items()}
    if isinstance(value, (tuple, list)):
        return [json_metrics(v) for v in value]
    return None if isinstance(value, float) and math.isnan(value) else value


def brier_history(history, selected):
    """按策略选出的轮次可能与价值误差最低的轮次不同。"""
    rows = [row for row in history if row.get("brier") is not None and math.isfinite(row["brier"])]
    best = min(rows, key=lambda row: row["brier"], default={})
    return {"selected held-out brier": selected.get("brier"), "min held-out brier": best.get("brier"),
            "min brier epoch": best.get("epoch")}


def coverage(samples, targets, idx):
    """只统计准入的局和决定。双座共享种子，按种子统计先手，按决定统计候选位置。"""
    games = np.unique(samples.game[idx])
    first = {str(seat): len(np.unique(samples.seed[games[samples.first[games] == seat]])) for seat in (1, 2)}
    labelled = idx[targets.has_belief[idx]]
    rows = np.bincount(targets.belief_row[labelled], minlength=targets.candidate.shape[1])
    warnings = []
    if not all(first.values()):
        warnings.append("single_first_seat")
    if not len(labelled):
        warnings.append("no_belief_labels")
    elif np.count_nonzero(rows) == 1:
        warnings.append("constant_belief_position")
    return {"first seat seeds": first, "belief row counts": rows.tolist(),
            "always first accuracy": float(rows[0] / len(labelled)) if len(labelled) else None,
            "warnings": warnings}


def refusal_report(samples, idx) -> dict:
    """格式 5 质量块的汇总（只统计给定的决定）：搜索过的决定数、尝试数按出口的分账（回传、拒答、死路加截断、作废、
    故障）、每个旗标碰过的决定数，以及碰过不计有效票出口的决定在搜索过的决定里的占比。分母是搜索过的决定
    （q_attempts > 0：换牌、唯一合法动作、老师座位不搜索）。没有质量块的样本（手工构造的）各项是 None。"""
    idx = np.asarray(idx, dtype=np.int64)
    if samples.q_flags is None:
        return {"search decisions": None, "attempts": None, "completed": None, "refused slots": None, "dead slots": None,
                "voided slots": None, "fault slots": None, "unindexed rows": None, "by flag": None, "refused decisions": None,
                "refused share": None}
    flags = samples.q_flags[idx]
    searched = samples.q_attempts[idx] > 0
    refused = samples.refused()[idx]
    count = int(searched.sum())
    return {
        "search decisions": count,
        "attempts": int(samples.q_attempts[idx].sum()), "completed": int(samples.q_completed[idx].sum()),
        "refused slots": int(samples.q_refused[idx].sum()), "dead slots": int(samples.q_dead[idx].sum()),
        "voided slots": int(samples.q_voided[idx].sum()), "fault slots": int(samples.q_fault[idx].sum()),
        "unindexed rows": int(samples.q_unindexed[idx].sum()),
        "by flag": {name: int(((flags & bit) != 0).sum()) for name, bit in S.Q_BITS.items()},
        "refused decisions": int(refused.sum()),
        "refused share": float(refused[searched].mean()) if count else None,
    }
