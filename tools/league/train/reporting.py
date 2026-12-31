"""训练和独立评估共用的指标与语料分布报告。"""
import math

import numpy as np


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
