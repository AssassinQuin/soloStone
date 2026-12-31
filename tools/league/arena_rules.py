"""对战计划和判定只依赖成对的结果，不调用模拟器。"""
from collections import Counter
from dataclasses import dataclass
import itertools
from typing import Callable


@dataclass(frozen=True)
class Schedule:
    decks: tuple[str, ...]
    games: int
    seed: int

    def __post_init__(self):
        n = len(self.decks)
        if (not n or self.games <= 0 or self.games % 2 or len(set(self.decks)) != n
                or self.seed < 1 or self.seed + self.games * n * (n + 1) // 2 > 2**31):
            raise ValueError("invalid games, decks or seed range")


# 给定两副牌、起始种子和候选座位，返回该组各局获胜座位及搜索统计。
Results = Callable[[str, str, int, int], tuple[list[int], dict[str, int]]]


def exact(wins, losses):
    """双侧精确符号检验，仅两局全胜或全败的种子提供方向信息。"""
    n = wins + losses
    term = total = 1
    for k in range(1, min(wins, losses) + 1):
        term = term * (n - k + 1) // k
        total += term
    return min(1.0, (2 * total) / (1 << n))


def judge(wins, losses, pairs, decks):
    """每对换座局全胜得 1，平分得 0.5。只报告候选资格，不替换权重。"""
    rate = .5 + (wins - losses) / (2 * pairs)
    p = exact(wins, losses)
    return dict(pairs=pairs, sweeps=wins, swept=losses, split=pairs - wins - losses,
                win_rate=rate, p=p, eligible=decks >= 5 and pairs >= 300 and rate >= .53 and p < .05)


def assess(schedule: Schedule, results: Results):
    """以同一份赛程消费实时或落盘结果，两局交换模型且不改变牌表和先后手。"""
    totals = {deck: [0, 0, 0] for deck in schedule.decks}
    wins = losses = pairs = 0
    matchups = []
    counts = Counter()
    for a, b in itertools.combinations_with_replacement(schedule.decks, 2):
        seed = schedule.seed + pairs
        left, first = results(a, b, seed, 1)
        right, second = results(a, b, seed, 2)
        for rows in (left, right):
            if len(rows) != schedule.games or any(w not in (1, 2) for w in rows):
                raise ValueError("invalid paired results")
        for stats in (first, second):
            longest = max(counts["max_steps"], stats.get("max_steps", 0))
            counts.update(stats)
            if "max_steps" in stats:
                counts["max_steps"] = longest
        w = sum(x == 1 and y == 2 for x, y in zip(left, right))
        l = sum(x == 2 and y == 1 for x, y in zip(left, right))
        wins += w
        losses += l
        pairs += schedule.games
        matchups.append(dict(a=a, b=b, seed=seed, sweeps=w, swept=l, split=schedule.games - w - l, health=[first, second]))
        for deck, seat, own, other in ((a, 1, left, right), (b, 2, right, left)):
            totals[deck][0] += own.count(seat)
            totals[deck][1] += other.count(seat)
            totals[deck][2] += schedule.games
    result = judge(wins, losses, pairs, len(totals))
    result["decks"] = {k: dict(candidate=c/n, champion=h/n, games=n) for k, (c, h, n) in totals.items()}
    result["review_decks"] = [k for k, (c, h, n) in totals.items() if (h - c) / n > .10]
    result["health"] = dict(counts)
    if counts["completed"]:
        result["depth"] = {k: counts[k] / counts["completed"] for k in ("steps", "turn1", "turn2", "turn4")}
    if counts["completed"] and "refused_leaves" in counts:
        result["refused_share"] = counts["refused_leaves"] / counts["completed"]
    result["blocked"] = [key for key in ("fallbacks", "faults", "void", "overflow") if counts[key]]
    if counts["completed"] and counts["refused_leaves"] >= counts["completed"]:
        result["blocked"].append("all leaves refused")
    if result["review_decks"]:
        result["blocked"].append("deck regression")
    if not result["eligible"]:
        result["blocked"].append("insufficient evidence")
    result["eligible"] = not result["blocked"]
    result["matchups"] = matchups
    return result
