"""胜率表（tools/league/winrates.py）：读模拟器 --matrix 写出的每局一行（tools/league/matrix.sh 收成的 tsv），出三样表。

    python -I -B tools/league/winrates.py <局.tsv> [<局.tsv>...] [--lists 牌表.md] [--matrix 牌表.tsv]

1. 卡组对卡组的胜率表，打到标准输出。行和列都是原型，格子里是行那个原型对列那个原型的胜率。
2. --lists：每副牌表对每副牌表，按原型对分块（markdown），格子是「胜率（打完的局数）」。
3. --matrix：整张牌表对牌表的矩阵（tsv），格子里是胜率。

同一对牌表只打一个方向：先点名的那副是一号位，先手逐局轮流（sim/league 的 --matrix）。原型对里两个方向合计。
没打完的局不算进胜率，另起一行报对数；平局算打完但不计胜负。多份文件按牌表对合在一起算。
"""
import argparse
import csv
import io
import sys
from collections import OrderedDict
from pathlib import Path


def read_games(text):
    """每局一行的文本 → 行的字典。表头之前的东西（构建的输出）不看。"""
    lines = text.splitlines()
    start = next((i for i, line in enumerate(lines) if line.startswith("key1\t")), None)
    if start is None:
        raise ValueError("no header line starting with 'key1\\t'")
    reader = csv.DictReader(io.StringIO("\n".join(lines[start:])), delimiter="\t")
    return [row for row in reader if row.get("key1")]


def pool(rows):
    """按牌表对合计：(一号位的键, 二号位的键) → [局数, 一号位赢, 二号位赢, 平, 没打完]；
    另给键 → (原型, deck_id 或键)，都按第一次出现的次序。"""
    pairs, decks = {}, OrderedDict()
    for row in rows:
        first, second = row["key1"], row["key2"]
        decks.setdefault(first, (row["archetype1"], row["deck1"] or first))
        decks.setdefault(second, (row["archetype2"], row["deck2"] or second))
        count = pairs.setdefault((first, second), [0, 0, 0, 0, 0])
        count[0] += 1
        if row["finished"] != "1":
            count[4] += 1
        elif row["tied"] == "1":
            count[3] += 1
        elif row["winner"] == "1":
            count[1] += 1
        elif row["winner"] == "2":
            count[2] += 1
    return pairs, decks


def against(pairs, first, second):
    """first 这副牌表对 second 的 [赢, 输, 平, 没打完]；数据里谁是二号位就倒过来。没打过是 None。"""
    count = pairs.get((first, second))
    if count is not None:
        return count[1:5]
    count = pairs.get((second, first))
    return None if count is None else [count[2], count[1], count[3], count[4]]


def archetype_totals(pairs, decks):
    """(行的原型, 列的原型) → [赢, 输, 平, 没打完]。"""
    totals = {}
    for first, second in pairs:
        a, b = decks[first][0], decks[second][0]
        cell = totals.setdefault((a, b), [0, 0, 0, 0])
        for i, value in enumerate(against(pairs, first, second)):
            cell[i] += value
        if a != b:
            cell = totals.setdefault((b, a), [0, 0, 0, 0])
            for i, value in enumerate(against(pairs, second, first)):
                cell[i] += value
    return totals


def percent(cell):
    """胜率（百分数）；没有分出胜负的局是 None。"""
    if cell is None or cell[0] + cell[1] == 0:
        return None
    return 100 * cell[0] / (cell[0] + cell[1])


def _mark(cell):
    value = percent(cell)
    return "-" if value is None else f"{value:.1f}"


def archetypes_in_order(decks):
    return list(OrderedDict.fromkeys(arch for arch, _ in decks.values()))


def decks_in_order(decks):
    """牌表的次序：原型按第一次出现排，同一个原型的牌表排在一起。"""
    names = archetypes_in_order(decks)
    return [key for arch in names for key, (key_arch, _) in decks.items() if key_arch == arch]


def render_archetypes(totals, decks):
    names = archetypes_in_order(decks)
    out = ["| 行对列 | " + " | ".join(names) + " |", "|---|" + "---|" * len(names)]
    for row in names:
        out.append(f"| {row} | " + " | ".join(_mark(totals.get((row, column))) for column in names) + " |")
    # 两个方向的对局是同一批：只报一次（行不排在列的后面）。
    order = {name: i for i, name in enumerate(names)}
    unfinished = [f"{row} 对 {column} {cell[3]}" for (row, column), cell in totals.items()
                  if cell[3] and order[row] <= order[column]]
    if unfinished:
        out += ["", "没打完的局（不算进胜率）：" + "；".join(unfinished)]
    return "\n".join(out)


def render_lists(pairs, decks):
    """每副牌表对每副牌表，按原型对分块：行是前面那个原型的牌表，列是后面那个原型的（同一个原型只列上三角）。"""
    names = archetypes_in_order(decks)
    keys = decks_in_order(decks)
    out = []
    for i, row_arch in enumerate(names):
        row_keys = [key for key in keys if decks[key][0] == row_arch]
        for column_arch in names[i:]:
            column_keys = [key for key in keys if decks[key][0] == column_arch]
            cells = {(r, c): against(pairs, r, c) for r in row_keys for c in column_keys
                     if (row_arch != column_arch or keys.index(r) <= keys.index(c))}
            cells = {pair: cell for pair, cell in cells.items() if cell is not None}
            if not cells:
                continue
            used_rows = [r for r in row_keys if any((r, c) in cells for c in column_keys)]
            used_columns = [c for c in column_keys if any((r, c) in cells for r in row_keys)]
            out += [f"#### {row_arch}（行）对 {column_arch}（列）", "",
                    "| 牌表 | " + " | ".join(decks[c][1] for c in used_columns) + " |",
                    "|---|" + "---|" * len(used_columns)]
            for r in used_rows:
                marks = []
                for c in used_columns:
                    cell = cells.get((r, c))
                    value = percent(cell)
                    marks.append("-" if value is None else f"{value:.0f} ({cell[0] + cell[1] + cell[2]})")
                out.append(f"| {decks[r][1]} | " + " | ".join(marks) + " |")
            out.append("")
    return "\n".join(out)


def render_matrix(pairs, decks):
    """整张矩阵：行那副对列那副的胜率（倒过来的对局也算），没打过留空。"""
    keys = decks_in_order(decks)
    lines = ["行对列\t" + "\t".join(decks[key][1] for key in keys)]
    for row in keys:
        marks = []
        for column in keys:
            value = percent(against(pairs, row, column))
            marks.append("" if value is None else f"{value:.1f}")
        lines.append(decks[row][1] + "\t" + "\t".join(marks))
    return "\n".join(lines) + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description="卡组对卡组的胜率表（读模拟器 --matrix 的每局一行）")
    parser.add_argument("games", nargs="+", help="matrix.sh 收成的 tsv，多份按牌表对合在一起")
    parser.add_argument("--lists", help="把每副牌表对每副牌表的分块表（markdown）写到这个文件")
    parser.add_argument("--matrix", help="把整张牌表矩阵（tsv）写到这个文件")
    args = parser.parse_args(argv)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    rows = []
    for path in args.games:
        rows += read_games(Path(path).read_text(encoding="utf-8"))
    pairs, decks = pool(rows)
    print(render_archetypes(archetype_totals(pairs, decks), decks))
    if args.lists:
        Path(args.lists).write_text(render_lists(pairs, decks), encoding="utf-8")
    if args.matrix:
        Path(args.matrix).write_text(render_matrix(pairs, decks), encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
