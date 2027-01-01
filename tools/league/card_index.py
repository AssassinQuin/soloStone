"""按卡牌 ID 合并引擎的公开定义，保留来源供补丁复核。"""
from __future__ import annotations

import json
import re
from pathlib import Path
from typing import NamedTuple


# CORE 复用同一 Configure 方法，LeagueCard 可写完整命名空间。
ATTRIBUTE_PREFIX = r"\[\s*(?:\w+\.)*"
COST, ATTACK, HEALTH, DURABILITY = 48, 47, 45, 187


def behavior_pin(row: dict) -> str:
    """旧快照只有总指纹，拆分后的行为登记只比较行为指纹。"""
    return row.get("behaviorFp", row.get("fp", ""))


def engine_numbers(row: dict) -> tuple:
    tags = {int(pair[0]): int(pair[1]) for pair in row.get("tags") or []}
    health = tags[HEALTH] if HEALTH in tags else tags.get(DURABILITY, 0)
    return tags.get(COST, 0), tags.get(ATTACK, 0), health


def source_numbers(row: dict) -> tuple:
    return row.get("cost") or 0, row.get("attack") or 0, row.get("health") or 0


class Definition(NamedTuple):
    source: str
    row: dict


# FromAssetId 保留的旧英雄技能与英雄技能印制版共用编号。
_SHARED = {807: {"CS2_034", "HERO_08bp"}, 725: {"CS2_102", "HERO_01bp"}}


def definitions(*, base: Path, wild: Path | None = None) -> dict[str, Definition]:
    """私有快照只在所属卡内部使用，禁止它遮蔽同 ID 的公开定义。"""
    result, assets = {}, {}
    for path, source in ((base, "base"), (wild, "wild")):
        if path is None or not path.exists():
            continue
        doc = json.loads(path.read_bytes())
        if isinstance(doc, list):
            doc = {"cards": doc}
        for part, rows in ((source, doc.get("cards", [])),
                           (source + ".overlay", doc.get("overlay", {}).get("cards", []))):
            for row in rows:
                if row.get("snapshot"):
                    continue
                cid = row["id"]
                if cid in result:
                    raise ValueError(f"{cid}: duplicate definition in {result[cid].source} and {part}")
                dbf = int(row.get("dbf") or row.get("dbfId") or 0)
                if dbf > 0:
                    other = assets.setdefault(dbf, cid)
                    if other != cid and {other, cid} != _SHARED.get(dbf):
                        raise ValueError(f"duplicate dbf {dbf}: {other}, {cid}")
                result[cid] = Definition(part, row)
    return result


def registration_sites(sets: Path) -> dict[str, list[str]]:
    """定位显式注册和旧 CardDef 写入点，供人工追踪。动态注册仍由引擎判定。"""
    sites = {}
    pattern = re.compile(
        rf'(?:\bcards\.Add\(\s*|cards\[\s*|{ATTRIBUTE_PREFIX}(?:League|Standard)Card\(\s*|'
        r'(?:register|Register)\([^,\n]+,\s*)"([\w]+)"'
    )
    inherited = re.compile(r"\bUsesLegacy\s*=\s*true\b")
    standard = re.compile(r"\bStandardModule\s*=\s*true\b")
    for path in sorted(sets.rglob("*.cs")):
        text = path.read_text(encoding="utf-8-sig")
        if "/*" in text:
            text = re.sub(r"/\*.*?\*/", lambda m: "\n" * m[0].count("\n"), text, flags=re.S)
        for number, line in enumerate(text.splitlines(), 1):
            line = line.partition("//")[0]
            for match in pattern.finditer(line):
                if match[0].startswith("cards[") and not re.match(r"\s*\]\s*=(?!=)", line[match.end():]):
                    continue
                label = ""
                if match[0].startswith("["):
                    args = line[match.end():].partition(")")[0]
                    phase = "standard" if standard.search(args) or "StandardCard(" in match[0] else "league"
                    label = f" [{phase}{'+CardDef' if inherited.search(args) else ''}]"
                sites.setdefault(match[1], []).append(f"{path.relative_to(sets)}:{number}{label}")
    return sites
