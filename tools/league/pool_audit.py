"""卡池与注册通道普查：源表、引擎卡文件、实现表、卡文件登记，一次数清。

实现表是容器里 LeagueProof `--implemented-dump-only` 配合 SOLOSTONE_DUMP_IMPLEMENTED 落的 TSV
（ImplementedDumpProof，列 id/implemented/set/type/collectible）。口径写在这里，换口径改代码并配测试：
  可收集：以源表的 collectible 为准，引擎卡文件不带 tag 185。
  标准池：facts/league/sets.json 里出现的全部系列代码，引擎 Loader/StandardSets 读的也是整份文件。
  狂野口径：源表可收集卡去掉皮肤、隐藏核心、怀旧经典三个系列；其余系列进不进狂野由负责人定，这里只报数。
  数值：费用 48、攻击 47、生命 45；武器耐久引擎放 tag 187、源表放 health，取得到哪个比哪个。
  proof：三条件（可收集、在实现表、已实现）卡分三档——tests/league/Cards/<ID>.cs 专属文件、"<ID>" 被任意 proof 文件提及、两者皆无。
不带 --dump 时只数源表、卡文件和登记通道。
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = "facts/league/source/cards.zh.json"
BASE = "facts/violet-hold-2026-09.json"
WILD = "facts/league/wild.json"
SETS = "facts/league/sets.json"
DUMP = "private/audit/implemented-dump.tsv"
CARD_SRC = "engine/SabberStoneCore/src"
LEAGUE_DIR = Path("CardSets/Client/Sets/League")
PROOFS = Path("tests/league")
COST, ATTACK, HEALTH, DURABILITY = 48, 47, 45, 187
NOT_A_POOL_SET = ("HERO_SKINS", "CORE_HIDDEN", "VANILLA")
TOP_SETS = 12
CARDS_ADD = re.compile(r'cards\.Add\("([^"]+)"')
LITERAL = re.compile(r'\s*"([^"]+)"')
QUOTED = re.compile(r'"([^"]+)"')
FINGERPRINT = re.compile(r"\bVersion\s*=")
DUMP_COMMAND = ("SOLOSTONE_DUMP_IMPLEMENTED=" + DUMP + " dotnet run -c Release --project tests/league/LeagueProof.csproj"
                " -- --implemented-dump-only")


def _json(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def engine_numbers(row: dict) -> tuple:
    tags = {int(pair[0]): int(pair[1]) for pair in row.get("tags") or []}
    health = tags[HEALTH] if HEALTH in tags else tags.get(DURABILITY, 0)
    return tags.get(COST, 0), tags.get(ATTACK, 0), health


def source_numbers(row: dict) -> tuple:
    return row.get("cost") or 0, row.get("attack") or 0, row.get("health") or 0


def engine_rows(path: Path) -> dict:
    """cards 与 overlay.cards 合并，同名行 overlay 覆盖外层。"""
    doc = _json(path)
    rows = {row["id"]: row for row in doc.get("cards") or []}
    rows.update({row["id"]: row for row in (doc.get("overlay") or {}).get("cards") or []})
    return rows


def standard_codes(path: Path) -> set:
    found = set()

    def walk(node):
        if isinstance(node, dict):
            if "code" in node:
                found.add(node["code"])
            for value in node.values():
                walk(value)
        elif isinstance(node, list):
            for value in node:
                walk(value)

    walk(_json(path))
    return found


def attribute_args(text: str, name: str) -> list:
    """每个 [Name(...)] 括号里的实参串；实参里有嵌套括号、字符串和换行，行注释里的示例不算。"""
    found, key, start = [], "[" + name + "(", 0
    while (at := text.find(key, start)) >= 0:
        if "//" in text[text.rfind("\n", 0, at) + 1:at]:
            start = at + len(key)
            continue
        depth, quote, i = 1, False, at + len(key)
        while i < len(text) and depth:
            char = text[i]
            if quote:
                if char == "\\":
                    i += 1
                elif char == '"':
                    quote = False
            elif char == '"':
                quote = True
            elif char == "(":
                depth += 1
            elif char == ")":
                depth -= 1
            i += 1
        found.append(text[at + len(key):i - 1])
        start = i
    return found


def _rank(counts: Counter, top: int) -> list:
    return sorted(counts.most_common(), key=lambda item: (-item[1], item[0]))[:top]


def _registered(text: str, name: str, fingerprinted: set) -> set:
    """一段源码里 [Name(...)] 登记的卡 id；带 Version 的一并记进 fingerprinted。"""
    ids = set()
    for args in attribute_args(text, name):
        match = LITERAL.match(args)
        if match:
            ids.add(match.group(1))
            if FINGERPRINT.search(args):
                fingerprinted.add(match.group(1))
    return ids


def registration(src: Path) -> dict:
    """三处登记：上游 *CardsGen.cs 的 CardDef、[StandardCard]、[LeagueCard]；外加 League 目录的文件形状。"""
    cards_add, league, standard = set(), set(), set()
    league_fingerprinted, standard_fingerprinted, per_file = set(), set(), {}
    for path in sorted(src.rglob("*.cs")):
        text = path.read_text(encoding="utf-8-sig")
        cards_add.update(CARDS_ADD.findall(text))
        standard |= _registered(text, "StandardCard", standard_fingerprinted)
        file_league = _registered(text, "LeagueCard", league_fingerprinted)
        league |= file_league
        if path.parent == src / LEAGUE_DIR:
            per_file[path.name] = file_league
    return {
        "cardsgen_files": len(list(src.rglob("*CardsGen.cs"))),
        "cardsgen_ids": len(cards_add),
        "standardcard_ids": len(standard),
        "standardcard_fingerprinted": len(standard_fingerprinted),
        "leaguecard_ids": len(league),
        "leaguecard_fingerprinted": len(league_fingerprinted),
        "league_and_cardsgen": len(league & cards_add),
        "standard_and_cardsgen": len(standard & cards_add),
        "league_and_standard": len(league & standard),
        "league_dir_files": len(per_file),
        "league_dir_with_attribute": sum(bool(ids) for ids in per_file.values()),
        "league_dir_multi_card": sum(len(ids) > 1 for ids in per_file.values()),
        "league_dir_helper": sum(not ids for ids in per_file.values()),
        "league_dir_not_named_by_own_id": sum(bool(ids) and name[:-3] not in ids for name, ids in per_file.items()),
    }


def read_dump(path: Path) -> dict:
    """实现表 TSV：id → 行。"""
    cells = [line.split("\t") for line in path.read_text(encoding="utf-8").splitlines() if line]
    return {row[0]: dict(zip(cells[0], row)) for row in cells[1:]}


def pool(table: dict, ids) -> dict:
    ids = list(ids)
    return {
        "total": len(ids),
        "in_table": sum(card in table for card in ids),
        "implemented": sum(table.get(card, {}).get("implemented") == "1" for card in ids),
    }


def proof_coverage(root: Path, collectible: set, table: dict) -> dict:
    """三条件卡（可收集、在实现表、已实现）的 proof 覆盖三档：专属文件、任意 proof 文件提及、两者皆无；tests 目录整体只扫一遍。"""
    candidates = {card for card in collectible if table.get(card, {}).get("implemented") == "1"}
    dedicated = {card for card in candidates if (root / PROOFS / "Cards" / f"{card}.cs").is_file()}
    quoted = set()
    for path in (root / PROOFS).rglob("*.cs"):
        quoted.update(QUOTED.findall(path.read_text(encoding="utf-8-sig", errors="replace")))
    mentioned = (candidates & quoted) - dedicated
    return {"dedicated": len(dedicated), "mentioned": len(mentioned),
            "unmentioned": len(candidates - dedicated - mentioned)}


def _mismatch(rows: dict, source: dict) -> set:
    return {card for card, row in rows.items() if card in source and engine_numbers(row) != source_numbers(source[card])}


def audit(root: Path, dump: Path | None = None) -> dict:
    source = {row["id"]: row for row in _json(root / SOURCE)}
    collectible = {card for card, row in source.items() if row.get("collectible")}
    base, wild = engine_rows(root / BASE), engine_rows(root / WILD)
    base_bad, wild_bad = _mismatch(base, source), _mismatch(wild, source)
    out = {
        "source_rows": len(source),
        "source_collectible": len(collectible),
        "source_sets": len({row.get("set") for row in source.values()}),
        "base_ids": len(base),
        "wild_ids": len(wild),
        "base_wild_overlap": len(set(base) & set(wild)),
        "base_number_mismatch_collectible": len(base_bad & collectible),
        "base_number_mismatch_all": len(base_bad),
        "wild_number_mismatch_collectible": len(wild_bad & collectible),
        "wild_number_mismatch_all": len(wild_bad),
        "registration": registration(root / CARD_SRC),
    }
    if dump is None:
        return out
    table = read_dump(dump)
    standard = {card for card in collectible if source[card].get("set") in standard_codes(root / SETS)}
    wild_pool = [card for card in collectible if source[card].get("set") not in NOT_A_POOL_SET]
    out["proof"] = proof_coverage(root, collectible, table)
    out["table"] = {"cards": len(table), "implemented": sum(row["implemented"] == "1" for row in table.values()),
                    "ids_not_in_source": len(set(table) - set(source))}
    out["standard"] = pool(table, standard)
    out["wild"] = dict(
        pool(table, wild_pool),
        missing_by_set=_rank(Counter(source[c]["set"] for c in wild_pool if c not in table), TOP_SETS),
        unimplemented_in_table_by_set=_rank(
            Counter(source[c]["set"] for c in wild_pool if c in table and table[c]["implemented"] != "1"), TOP_SETS))
    return out


def _flat(node: dict) -> str:
    return " ".join(f"{key}={value}" for key, value in node.items())


def _lines(report: dict) -> list:
    registration = report["registration"]
    lines = [
        f"source rows={report['source_rows']} collectible={report['source_collectible']} sets={report['source_sets']}",
        "files " + " ".join(f"{key}={report[key]}" for key in (
            "base_ids", "wild_ids", "base_wild_overlap", "base_number_mismatch_collectible", "base_number_mismatch_all",
            "wild_number_mismatch_collectible", "wild_number_mismatch_all")),
        "channels " + _flat({key: value for key, value in registration.items() if not key.startswith("league_dir")}),
        "league_dir " + _flat({key: value for key, value in registration.items() if key.startswith("league_dir")}),
    ]
    if "proof" in report:
        lines.append("proof " + _flat(report["proof"]))
    if "table" in report:
        lines += [f"table {_flat(report['table'])}", "standard " + _flat(report["standard"]), "wild " + _flat(report["wild"])]
    else:
        lines.append(f"table: pass --dump, produced in the container by: {DUMP_COMMAND}")
    return lines


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="卡池与注册通道普查")
    parser.add_argument("--root", type=Path, default=ROOT)
    parser.add_argument("--dump", type=Path, help="实现表 TSV；不给就不数引擎表和卡池")
    parser.add_argument("--json", action="store_true", help="输出整份结果的 JSON")
    args = parser.parse_args(argv)
    report = audit(args.root, args.dump)
    print(json.dumps(report, ensure_ascii=False, sort_keys=True) if args.json else "\n".join(_lines(report)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
