"""怎么赢的、怎么输的，按对手的原型分开数（负责人 2026-12-14：“要记录赢法，输法”）。

    python -I -B tools/train_league.py winloss --run <一轮的目录> --seed <那一轮的起始种子>

一轮模拟里，拿着野猪术的那个座位每个份一个样本文件（shard<i>of6-<种子>-seat<n>.ls1），每局的 8 个统计按打的次序写；
同一份的每局一行（t-<i>.tsv）里有对手的原型。两样按次序对上，一局归成下面的一种：
  赢：靠剑（出过剑）· 靠恩佐斯站场（恩佐斯上过场、没出剑）· 恩佐斯没出来就赢了
  输：恩佐斯还没弃掉就死了 · 弃了、恩佐斯没上场 · 恩佐斯在场、没出剑 · 出了剑还输
没打完和平局各算一类。统计的次序是 sim/league/BoarlockLinePolicy.cs 的 Watch 写的那 8 个。
"""
from __future__ import annotations

import csv
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np

from . import samples as S

BOARLOCK = "db69f7397791"
WON_SWORD, WON_BOARD, WON_EARLY = "won: Sword", "won: N'Zoth on the board", "won: without N'Zoth"
LOST_EARLY, LOST_SETUP, LOST_BOARD, LOST_SWORD = ("lost: N'Zoth never discarded", "lost: N'Zoth discarded, never came down",
                                                  "lost: N'Zoth on the board, no Sword", "lost: Sword out")
UNFINISHED, TIED = "not finished", "tied"
KINDS = (WON_SWORD, WON_BOARD, WON_EARLY, LOST_EARLY, LOST_SETUP, LOST_BOARD, LOST_SWORD, UNFINISHED, TIED)


def classify(stats, won: bool) -> str:
    """一局怎么结束的：出过剑、恩佐斯上过场、恩佐斯弃掉了，各是每局统计里的第 3、4、7 个。"""
    sword, on_board, discarded = stats[2] == 1, stats[3] == 1, stats[6] == 1
    if won:
        return WON_SWORD if sword else WON_BOARD if on_board else WON_EARLY
    if not discarded:
        return LOST_EARLY
    if not on_board:
        return LOST_SETUP
    return LOST_SWORD if sword else LOST_BOARD


def table(run, seed: int) -> list:
    """每个原型一行：局数、赢的比例、每一种结束方式占的比例。最后一行是 ALL。"""
    run = Path(run)
    counted = defaultdict(Counter)
    order = []
    for shard in range(6):
        path = run / f"t-{shard}.tsv"
        if not path.exists():
            continue
        with path.open(encoding="utf-8", errors="replace", newline="") as handle:
            rows = list(csv.DictReader(handle, delimiter="\t"))
        for seat in (1, 2):
            samples = run / f"shard{shard}of6-{seed}-seat{seat}.ls1"
            mine = [row for row in rows if row[f"deck{seat}"] == BOARLOCK]
            if not samples.exists() or not mine:
                continue
            s = S.load([samples])
            if len(s.winner) != len(mine):
                raise ValueError(f"{samples}: {len(s.winner)} games against {len(mine)} rows of the table; the two no longer run in the same order")
            for row, stats, winner, finished in zip(mine, s.stats, s.winner, s.finished):
                archetype = row[f"archetype{3 - seat}"]
                if archetype not in order:
                    order.append(archetype)
                if finished != 1:
                    counted[archetype][UNFINISHED] += 1
                elif winner == 0:
                    counted[archetype][TIED] += 1
                else:
                    counted[archetype][classify(stats, winner == seat)] += 1
    total = Counter()
    lines = []
    for archetype in sorted(order, key=lambda name: -sum(counted[name].values())) + ["ALL"]:
        counts = total if archetype == "ALL" else counted[archetype]
        if archetype != "ALL":
            total.update(counts)
        games = sum(counts.values())
        won = sum(counts[kind] for kind in (WON_SWORD, WON_BOARD, WON_EARLY))
        lines.append([archetype, games, won / games if games else float("nan")] + [counts[kind] / games if games else float("nan") for kind in KINDS])
    return lines


def show(run, seed: int) -> int:
    print("archetype\tgames\twon\t" + "\t".join(KINDS))
    for archetype, games, won, *shares in table(run, seed):
        print(f"{archetype}\t{games}\t{won:.0%}\t" + "\t".join(f"{share:.0%}" for share in shares))
    return 0
