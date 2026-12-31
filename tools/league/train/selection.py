"""同一个指标定义驱动训练头检查、早停和最佳检查点选择。"""
from dataclasses import dataclass
import math


@dataclass(frozen=True)
class Metric:
    head: str
    key: str
    title: str
    higher: bool = False

    def improved(self, result, best):
        """非有限值不能立为基准，差值在浮点容差内时保留较早的轮次。"""
        value = result[self.key]
        if value is None or not math.isfinite(value):
            raise ValueError(f"invalid selection metric {self.key}")
        if best is None:
            return True
        gain = value - best[self.key]
        return (gain if self.higher else -gain) > 1e-6


METRICS = {
    "visits": Metric("policy", "visit_ce", "visit cross-entropy"),
    "pooled": Metric("value", "brier", "Brier"),
    "within": Metric("value", "brier_within", "within-matchup Brier"),
    "agreement": Metric("policy", "agreement", "behavior agreement", higher=True),
}


def choose(requested, trained, has_search):
    """搜索训练优先访问分布。仅有普通动作或未训练策略头时默认看价值校准。"""
    name = requested or ("visits" if has_search and "policy" in trained else "pooled")
    metric = METRICS[name]
    if metric.head not in trained:
        raise ValueError(f"the head set has no {metric.head} head to fit: selected {name}")
    return name, metric
