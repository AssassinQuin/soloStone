"""卡×对阵归因（tools/league/attribution.py）：样本库里「哪张卡在对阵 Z 里值钱」的条件胜率差表
（感知计划任务 1，docs/superpowers/plans/2026-12-24-round7-perception-plan.md §1；任务 8 关键卡辅助头的标签源与验证器）。

  python -I -B tools/league/attribution.py card  --samples <目录...> [--turn 6] [--min-with 1] [--out <tsv|json>]
  python -I -B tools/league/attribution.py route --samples <目录...> [--turn 6] [--routes <json>] [--out <json>]

条件（两个子命令同款）：这局自己座位的普通决定（kind != 0）里、决定回合 ≤ --turn 的动作行打出过该卡（acard ≥ 0）。
只数打完了的局，没打完的两侧都不进（stdout 尾行报数）；胜负照 Samples.outcome 的口径（赢 1、输 0、平 0.5）；
win_with / win_without 是条件两侧的胜率，delta = win_with − win_without，n_with + n_without = 该分组的打完局数。

card 按（我方原型，对方原型，卡）出表，原型照 diagnostics.layer3 的读法按局取 mine_arch / their_arch。
route 按路线分组出同款条件计数：路线 = 牌表键 × 类号（类号只在同一副牌表里可比，键进组名）。route_class 不是样本里
现成的列——训练侧 Targets.route_class 是 Routes.label 算出来的（batches.py），这里同款：--routes 给训练存的
Routes.to_json 载荷；不给就在赢了的打完局上按同一配方现算（Routes.fit，numpy，不依赖 torch）。
缺省表头+表到 stdout；--out 给了写文件（.json 是 JSON，其余 TSV），约定落 private/analysis/（不入库）。
"""
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

_TOOLS = str(Path(__file__).resolve().parents[1])
if _TOOLS not in sys.path:
    sys.path.insert(0, _TOOLS)

import numpy as np  # noqa: E402

from league.train import samples as S  # noqa: E402

COLUMNS = ("own_arch", "opp_arch", "card_id", "n_with", "n_without", "win_with", "win_without", "delta")
ROUTE_COLUMNS = ("route", "card_id", "n_with", "n_without", "win_with", "win_without", "delta")


def early_cards(s: S.Samples, turn: int) -> dict:
    """每份记录前 turn 回合内自己动作行里打出过的卡（局号 → 词表序号集合）。
    只看普通决定：换牌决定真样本里动作数恒 0（samples.py 的格式注），按 kind 挡是防御；acard < 0 的动作行
    （不落卡的动作，如英雄技能）不进条件。决定按 s.game 归局——一份记录就是一个座位记的一局。"""
    kinds = np.asarray(s.kind)
    turns = np.asarray(s.turn)
    dec = np.nonzero((kinds != 0) & (turns <= turn))[0]
    played: dict = {}
    if not len(dec):
        return played
    lo = s.astart[dec]
    counts = (s.astart[dec + 1] - lo).astype(np.int64)
    total = int(counts.sum())
    if not total:
        return played
    rows = np.repeat(lo, counts) + (np.arange(total) - np.repeat(np.cumsum(counts) - counts, counts))
    games = np.repeat(s.game[dec], counts)
    cards = np.asarray(s.acard)[rows]
    keep = cards >= 0
    for g, c in zip(games[keep].tolist(), cards[keep].tolist()):
        played.setdefault(g, set()).add(c)
    return played


def won_by_record(s: S.Samples) -> list:
    """每份记录的胜负（1 赢 0 输 0.5 平局，没打完 None）：outcome() 的按局版——同一局两个座位各一份记录，
    胜负各从自己座位看（record_seat）。"""
    seat = s.record_seat()
    finished = np.asarray(s.finished) == 1
    out: list = [None] * s.games
    for g in np.nonzero(finished)[0].tolist():
        winner = int(s.winner[g])
        out[g] = 0.5 if winner == 0 else (1.0 if winner == int(seat[g]) else 0.0)
    return out


def arch_name(s: S.Samples, arch: int) -> str:
    """原型序号 → 名字；-1（写样本时没给原型表）和越界按未知合并成一个「?」，不编名字。"""
    return s.arch_names[arch] if 0 <= arch < len(s.arch_names) else "?"


def card_games(s: S.Samples, turn: int) -> list:
    """card 子命令的逐局 (own, opp, played, won)：原型照 diagnostics.layer3 的读法按局取 mine_arch / their_arch
    （真样本是 [局数]，合成样本的 their_arch 是按决定长的——取前 G 个同值，两边都对）；卡的词表序号在这里
    换成 ID 字符串（表和 JSON 都按 ID 出）。没打完的局不进。"""
    played = early_cards(s, turn)
    at = np.arange(s.games)
    mine = np.asarray(s.mine_arch)[at]
    their = np.asarray(s.their_arch)[at]
    won = won_by_record(s)
    return [(arch_name(s, int(mine[g])), arch_name(s, int(their[g])),
             frozenset(s.vocab[c] for c in played.get(g, ())), won[g])
            for g in range(s.games) if won[g] is not None]


def route_games(s: S.Samples, turn: int, routes: S.Routes) -> list:
    """route 子命令的逐局 (route, played, won)：组名 = 牌表键 # 类号（Routes.label 的类号，键进名才不会把不同
    牌表的同类号并成一组）；卡的词表序号换成 ID 字符串。没有牌表键、没聚到类（-1）、没打完的局不进。"""
    played = early_cards(s, turn)
    labels = np.asarray(routes.label(s))
    keys = s.route_keys()
    won = won_by_record(s)
    out = []
    for g in range(s.games):
        if won[g] is None or not keys[g] or labels[g] < 0:
            continue
        out.append((f"{keys[g]}#{int(labels[g])}", frozenset(s.vocab[c] for c in played.get(g, ())), won[g]))
    return out


def _aggregate(games) -> dict:
    """条件计数的算术（card_delta / route_delta 共用）：games 是逐局 (组键, played, won)。
    每组先记局数与胜负和，条件命中的局再记一次；win_without 用差值（组总和 − 命中侧）而不是重扫一遍，
    所以 n_with + n_without 恒等于组局数、两侧的胜率永远同基。没打完的局由调用方剔除。"""
    total, hit = {}, {}
    for group, played, won in games:
        cell = total.setdefault(group, [0, 0.0])
        cell[0] += 1
        cell[1] += won
        for card in played:
            row = hit.setdefault((group, card), [0, 0.0])
            row[0] += 1
            row[1] += won
    per_group: dict = {}
    for (group, card), row in hit.items():
        per_group.setdefault(group, []).append((card, row))
    out = {}
    for group, (n_games, won_sum) in total.items():
        rows = []
        for card, (n_with, win_with_sum) in sorted(per_group.get(group, ()), key=lambda item: str(item[0])):
            n_without = n_games - n_with
            win_with = win_with_sum / n_with
            win_without = (won_sum - win_with_sum) / n_without if n_without else None
            rows.append(dict(card=card, n_with=n_with, n_without=n_without, win_with=win_with,
                             win_without=win_without,
                             delta=None if win_without is None else win_with - win_without))
        out[group] = rows
    return out


def card_delta(games) -> list:
    """逐 (own, opp, card) 的条件胜率差（计划 §1 的纯函数核）：games 是逐局 (own, opp, played, won)，
    played 是这局前窗内打出过的卡集合、won 是胜负（1/0/0.5）。"""
    keyed = [((own, opp), played, won) for own, opp, played, won in games]
    out = []
    for (own, opp), rows in sorted(_aggregate(keyed).items()):
        out += [dict(own_arch=own, opp_arch=opp, card_id=row["card"],
                     **{key: row[key] for key in ("n_with", "n_without", "win_with", "win_without", "delta")})
                for row in rows]
    return out


def route_delta(games) -> list:
    """逐 (route, card) 的同款条件计数：games 是逐局 (route, played, won)。"""
    out = []
    for route, rows in sorted(_aggregate(games).items()):
        out += [dict(route=route, card_id=row["card"],
                     **{key: row[key] for key in ("n_with", "n_without", "win_with", "win_without", "delta")})
                for row in rows]
    return out


def _cell(value) -> str:
    """TSV 的一格：无定义（win_without 没有分母、delta 跟着无定义）是「-」，浮点四位，其余原样。"""
    if value is None:
        return "-"
    return f"{value:.4f}" if isinstance(value, float) else str(value)


def _emit(columns, rows, args, meta) -> None:
    """缺省表头+表到 stdout；--out 给了写文件（.json 是 JSON——数四舍五入到四位、无定义是 null，其余 TSV——
    与 stdout 同一张表）并只在 stdout 报一行摘要。约定落 private/analysis/。"""
    table = "\n".join(["\t".join(columns)] + ["\t".join(_cell(row[c]) for c in columns) for row in rows]) + "\n"
    if not args.out:
        sys.stdout.write(table)
        return
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    if out.suffix.lower() == ".json":
        payload = dict(meta, rows=[{c: (round(row[c], 4) if isinstance(row[c], float) else row[c]) for c in columns}
                                   for row in rows])
        out.write_text(json.dumps(payload, ensure_ascii=False, indent=1), encoding="utf-8")
    else:
        out.write_text(table, encoding="utf-8")
    print(f"[attribution] {args.command}: {meta['rows']} 行（{meta['groups']} 组）、"
          f"{meta['games_finished']}/{meta['games']} 局打完进表 → {out}")


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="卡×对阵归因：条件胜率差表（card 对阵表 / route 路线表）")
    sub = parser.add_subparsers(dest="command", required=True)
    card = sub.add_parser("card", help="按（我方原型，对方原型，卡）出表")
    route = sub.add_parser("route", help="按路线（牌表键 × 类号）出同款表")
    for one in (card, route):
        one.add_argument("--samples", nargs="+", required=True, help="样本目录（.ls4），多目录合并")
        one.add_argument("--turn", type=int, default=6, help="条件窗：决定的回合 ≤ 它算「前 N 回合内打出」（缺省 6）")
        one.add_argument("--min-with", type=int, default=1, help="条件命中局数低于它的行不进表（压噪）")
        one.add_argument("--out", help="写文件（.json 是 JSON，其余 TSV）；缺省表头+表到 stdout")
    route.add_argument("--routes", help="训练存的路线聚类（Routes.to_json 载荷的 json）；缺省在赢了的打完局上现算")
    route.add_argument("--classes", type=int, default=4, help="现算路线的类数（训练侧 model.ROUTE_CLASSES 的缺省）")
    route.add_argument("--min-games", type=int, default=S.ROUTE_MIN_GAMES, help="现算路线：赢局少于它的牌表不聚")
    route.add_argument("--min-share", type=float, default=S.ROUTE_MIN_SHARE, help="现算路线：特征卡的出场份额下限")
    args = parser.parse_args(argv)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    paths = []
    for directory in args.samples:
        if not Path(directory).is_dir():
            parser.error(f"--samples: {directory} 不是目录")
        paths += S.files_in(Path(directory))          # 混进旧格式（samples/2、/3）的目录在这里报
    if not paths:
        parser.error(f"--samples: {'、'.join(args.samples)} 里没有 .ls4 样本文件")
    s = S.load(paths)
    finished = int((np.asarray(s.finished) == 1).sum())
    common = dict(turn=args.turn, min_with=args.min_with, samples="; ".join(args.samples),
                  files=len(paths), games=int(s.games), games_finished=finished)
    if args.command == "card":
        rows = [row for row in card_delta(card_games(s, args.turn)) if row["n_with"] >= args.min_with]
        groups = len({(row["own_arch"], row["opp_arch"]) for row in rows})
        _emit(COLUMNS, rows, args, dict(command="card", rows=len(rows), groups=groups, **common))
        return 0
    if args.routes is not None:
        try:
            payload = json.loads(Path(args.routes).read_text(encoding="utf-8-sig"))   # utf-8-sig：PowerShell 写的带 BOM 也读
            routes = S.Routes.from_json(payload.get("routes", payload), s.vocab)
        except (OSError, ValueError, KeyError, TypeError) as error:
            parser.error(f"--routes: 读不出来（{error}）；要 Routes.to_json 的载荷（classes + decks）")
        source = f"file {args.routes}"
    else:
        routes = S.Routes.fit(s, np.nonzero(s.won())[0], classes=args.classes,
                              min_share=args.min_share, min_games=args.min_games)
        source = f"fit classes={args.classes} min_games={args.min_games} min_share={args.min_share}"
    games = route_games(s, args.turn, routes)
    rows = [row for row in route_delta(games) if row["n_with"] >= args.min_with]
    meta = dict(command="route", rows=len(rows), groups=len({row["route"] for row in rows}),
                routes_source=source, routes_keys=sorted(routes.decks),
                routes_unrouted=finished - len(games), **common)
    _emit(ROUTE_COLUMNS, rows, args, meta)
    return 0


if __name__ == "__main__":
    sys.exit(main())
