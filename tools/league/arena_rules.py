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


# 给定两副牌、起始种子和候选座位，返回该组各局胜方（胜 1/2、平局 0、缺证 None）、
# 落盘证据的缺陷清单和搜索统计。
Results = Callable[[str, str, int, int], tuple[list, list, dict]]


def score(winner, seat):
    """候选在本局的原始分：胜 1、平 0.5、负 0；seat 是候选座次，winner 是胜方座次（平局 0）。"""
    if winner == 0:
        return .5
    return 1.0 if winner == seat else 0.0


def exact(wins, losses):
    """双侧精确符号检验；方向来自每种子两局总分与 1 的比较，一胜一平、一负一平同样计入。"""
    n = wins + losses
    term = total = 1
    for k in range(1, min(wins, losses) + 1):
        term = term * (n - k + 1) // k
        total += term
    return min(1.0, (2 * total) / (1 << n))


def judge(wins, losses, pairs, decks, ties, points):
    """每对换座局按种子给方向：两局总分高于 1 记正、低于 1 记负，等分只进胜率。

    pairs 是证据齐全的种子对数，points 是候选的逐局原始分合计，ties 是平局局数。
    只报告复核建议，不替换权重。
    """
    games = 2 * pairs
    if not games:
        rate, p = .5, 1.0
    else:
        rate = points / games
        if not ties:
            rate = .5 + (wins - losses) / (2 * pairs)  # 无平局时与旧口径逐位一致
        p = exact(wins, losses)
    return dict(pairs=pairs, sweeps=wins, swept=losses, split=pairs - wins - losses,
                ties=ties, candidate_points=points, champion_points=games - points,
                rate_games=games, sign_games=wins + losses, win_rate=rate, p=p,
                eligible=decks >= 5 and pairs >= 300 and rate >= .53 and p < .05)


def assess(schedule: Schedule, results: Results):
    """以同一份赛程消费实时或落盘结果，两局交换模型且不改变牌表和先后手。

    已完平局双方各计半分并继续；缺证或损坏的种子不出方向也不计分，只把结论降级为不正式。
    """
    totals = {deck: [0.0, 0.0, 0] for deck in schedule.decks}
    wins = losses = pairs = complete = ties = 0
    points = 0.0
    problems: list = []
    matchups = []
    counts = Counter()
    for a, b in itertools.combinations_with_replacement(schedule.decks, 2):
        seed = schedule.seed + pairs
        left, left_bad, first = results(a, b, seed, 1)
        right, right_bad, second = results(a, b, seed, 2)
        problems += left_bad + right_bad
        for rows in (left, right):
            if len(rows) != schedule.games or any(w not in (0, 1, 2, None) for w in rows):
                raise ValueError("invalid paired results")
        for stats in (first, second):
            longest = max(counts["max_steps"], stats.get("max_steps", 0))
            counts.update(stats)
            if "max_steps" in stats:
                counts["max_steps"] = longest
        w = l = used = seed_ties = 0
        seed_points = 0.0
        for x, y in zip(left, right):
            if x is None or y is None:
                continue
            used += 1
            pair = score(x, 1) + score(y, 2)
            seed_points += pair
            seed_ties += (x == 0) + (y == 0)
            w += pair > 1
            l += pair < 1
        wins += w
        losses += l
        complete += used
        ties += seed_ties
        points += seed_points
        matchups.append(dict(a=a, b=b, seed=seed, sweeps=w, swept=l, split=used - w - l,
                             incomplete=schedule.games - used, ties=seed_ties,
                             candidate_points=seed_points, champion_points=2 * used - seed_points,
                             health=[first, second]))
        # 按座分摊：候选列只计候选持该牌表那座的局，冠军列只计另一座（冠军在彼座占同座次）。
        for deck, seat, own, other in ((a, 1, left, right), (b, 2, right, left)):
            for x in own:
                if x is not None:
                    totals[deck][0] += score(x, seat)
            for y in other:
                if y is not None:
                    totals[deck][1] += score(y, seat)
            totals[deck][2] += sum(x is not None for x in own)
        pairs += schedule.games
    result = judge(wins, losses, complete, len(totals), ties, points)
    result["decks"] = {k: dict(candidate=c / n if n else .5, champion=h / n if n else .5, games=n)
                       for k, (c, h, n) in totals.items()}
    result["review_decks"] = [k for k, (c, h, n) in totals.items() if n and (h - c) / n > .10]
    result["health"] = dict(counts)
    if counts["completed"]:
        result["depth"] = {k: counts[k] / counts["completed"] for k in ("steps", "turn1", "turn2", "turn4")}
    # 拒答和填充按尝试数摊（格式 5 的汇总行带 attempts）：refused_share 是停在拒答叶的槽占尝试数的比例，dead_share 是死路加
    # 截断的槽；旧日志没有 attempts 时退按完成数算 refused_share。两者只降级（health_status degraded），不拦判定。
    attempts = counts.get("attempts")
    if "refused_leaves" in counts:
        if attempts:
            result["refused_share"] = counts["refused_leaves"] / attempts
        elif counts["completed"]:
            result["refused_share"] = counts["refused_leaves"] / counts["completed"]
    if attempts:
        result["dead_share"] = (counts.get("dead_ends", 0) + counts.get("truncated", 0)) / attempts
    refused_share, dead_share = result.get("refused_share", 0.0), result.get("dead_share", 0.0)
    result["health_status"] = "degraded" if (refused_share or dead_share) else "ok"
    result["blocked"] = [key for key in ("fallbacks", "faults", "void", "overflow") if counts[key]]
    if counts["completed"] and counts["refused_leaves"] >= counts["completed"]:
        result["blocked"].append("all leaves refused")
    if result["review_decks"]:
        result["blocked"].append("deck regression")
    if problems or complete < pairs:
        result["blocked"].append("incomplete records")
    result["problems"] = problems
    if not result["eligible"]:
        result["blocked"].append("insufficient evidence")
    result["eligible"] = not result["blocked"]
    result["matchups"] = matchups
    return result
