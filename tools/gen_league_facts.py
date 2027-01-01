"""生成联赛用的卡牌定义 —— 数据来自 HearthstoneJSON 的卡表(tools/league/carddb.py update 下载并精简)。

SoloStone 自带的 facts/violet-hold-2026-09.json 只有 2019 年及以前的卡和作者做过的 2025-2026
扩展包, 狂野联赛要用的 2020-2024 年的卡没有定义。本脚本从卡表生成 wild.json(引擎里没有的卡,
行格式同自带文件的 overlay 行), 由引擎在加载自带定义之后合并(Loader/LeagueFacts.cs); 自带文件
里与卡表不一致的行由 --refresh-base 原位写成卡表值 —— 卡表(狂野)是唯一数据源, 引擎里每张卡只有
一份定义, 不再有第二份校正文件(2026-12-21 双版本退役, wild-patch.json 已删)。

数值与身份以中文卡表为准; 英文名字和文本取同一来源的 enUS 版(引擎的 AI 按英文文本识别卡牌
角色)。标签编号用 hearthstone 包里的枚举, 与官方数据一致(2026-12-08 用带名字的 337 个标签核对过)。

    python tools/gen_league_facts.py            # 全部用默认路径, 直接重写 facts/league/wild.json
    python tools/gen_league_facts.py --refresh-base   # 顺带把基文件里与卡表不一致的行写成卡表值
    python tools/gen_league_facts.py --cards <cards.zh.json> --en <cards.en.json> \
        --pool <wild-meta.json> [--ids extra.txt ...] [--out <out.json>] [--refresh-base [路径]]

- 卡表: python tools/league/carddb.py update 下载到 facts/league/source/ 并记下这次更新的差量。
- 每行的 fp 是这张卡在卡表里的版本指纹(league/carddb.py 的 card_version); 卡文件里 [LeagueCard("ID", Version = "…")]
  记的是行为写成时对照的那一版, python tools/league/carddb.py stale 列出对不上的卡。基文件里刷新过的行
  也带 fp, 由同一套检查认领。
- 与卡表不一致的行每次运行都打「引擎行 ≠ 卡表行」报告; --refresh-base 把它们写进基文件(不改手,
  行由工具重生成): 标签 = 原行打底、卡表覆盖(扩展包 183 引擎自己管), 名字/文本取卡表, refs 换成
  卡表的 referencedTags, fp 记下这一版。行为、出牌条件、entourage 等引擎自有字段不动。
- 卡牌 ID 来自对手池(全部版本的牌表 + 副牌组 + 近似卡池), 再加 --ids 里的补充(衍生物、英雄技能等)。
- 缺任何一张卡、或中英文两版的编号对不上, 都报错退出, 不悄悄少一张。

卡牌名字、文本和数值归 Blizzard Entertainment 所有, 与 facts/ 里其他文件一样(见 facts/README.md)。
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from pathlib import Path

from hearthstone.enums import CardClass, CardSet, CardType, GameTag, Race, Rarity, SpellSchool

sys.path.insert(0, str(Path(__file__).resolve().parent))

from league.card_index import definitions, engine_numbers, source_numbers
from league.carddb import fingerprints, norm_text  # noqa: E402

TAG = {"type": 202, "set": 183, "class": 199, "rarity": 203, "collectible": 321, "elite": 114, "cost": 48,
       "atk": 47, "health": 45, "race": 200, "spell_school": 1635, "armor": 292, "hero_power": 380,
       "overload": 215, "spellpower": 192, "multi_class": 476,
       "blood": 2196, "frost": 2197, "unholy": 2198}
# 第二种族的标签, 与引擎 Card.AdditionalRaceTags 一一对应; 表外的种族(图腾等)引擎不认, 不写。
EXTRA_RACE_TAG = {"PIRATE": 2522, "DRAGON": 2523, "DRAENEI": 2525, "UNDEAD": 2534, "MURLOC": 2536,
                  "DEMON": 2537, "MECHANICAL": 2539, "ELEMENTAL": 2540, "BEAST": 2542, "QUILBOAR": 2546,
                  "NAGA": 2553}


# hearthstone 包的 CardSet 还没收的扩展包(包比游戏版本旧): 编号取自引擎自带定义里该扩展包的标签
# (2026-12-08 核对: BE 的行标签 183 = 1994)。再冒出别的就报错, 不猜。
# (2026-12-17 核对: ESCAPEFROM_VIOLET_HOLD = 1988、CORE_HIDDEN = 1810, 取自 hearthstone 9.20.12 的枚举——
#  宿主机 9.20.2 不认这三个集合, 量具的工具测试在旧包环境全红; 新枚举环境走 CardSet 分支, 不受此行影响。)
SET_FALLBACK = {"BE": 1994, "CORE_HIDDEN": 1810, "ESCAPEFROM_VIOLET_HOLD": 1988}

# 任务线的各段任务(2026-12-10, 恶魔之种 SW_091/SW_091t/SW_091t3)。卡表给它们的 mechanics 只有
# LIFESTEAL, 不带 QUEST(HSJSON 对任务线走单独的 questline 字段, 这份导出没带, 文本里的"Questline:"
# 才是标记)。游戏里它们是任务, 引擎按 GameTag.QUEST(462)才走任务安装, 所以按文本补上这个标签。
QUESTLINE_QUESTS = {"SW_091", "SW_091t", "SW_091t3"}


def to_tags(c: dict) -> dict[int, int]:
    """卡表条目 → 官方标签编号 → 值。武器的耐久和地标的冷却都在 health 里。"""
    tags: dict[int, int] = {}

    def put(name: str, value) -> None:
        if value is not None:
            tags[TAG[name]] = int(value)

    put("type", CardType[c["type"]])
    put("set", int(CardSet[c["set"]]) if c["set"] in CardSet.__members__ else SET_FALLBACK[c["set"]])
    if c.get("cardClass"):
        put("class", CardClass[c["cardClass"]])
    if c.get("rarity"):
        put("rarity", Rarity[c["rarity"]])
    put("collectible", 1 if c.get("collectible") else 0)
    put("elite", 1 if c.get("elite") else None)
    put("cost", c.get("cost"))
    put("atk", c.get("attack"))
    put("health", c.get("health"))
    races = c.get("races") or ([c["race"]] if c.get("race") else [])
    primary = c.get("race") or (races[0] if races else None)
    if primary:                              # race 是主种族(标签 200); races 是全部种族, 顺序不保证
        put("race", Race[primary])
        for race in races:
            if race != primary and race in EXTRA_RACE_TAG:
                tags[EXTRA_RACE_TAG[race]] = 1
    put("spell_school", SpellSchool[c["spellSchool"]] if c.get("spellSchool") else None)
    for mechanic in c.get("mechanics") or []:
        if mechanic not in GameTag.__members__:
            raise SystemExit(f"{c['id']}: hearthstone 包里没有机制标签 {mechanic}(包太旧?)")
        tags.setdefault(int(GameTag[mechanic]), 1)
    # 任务线卡在卡表里不带 mechanics，而出牌路径（CastSpell → QuestRules.Install）靠 QUEST
    # 标签在卡牌加载时认出任务（Card.IsQuest 只在构造时算一次）。按文本补齐三个任务线标签：
    # 362=QUEST、1725=QUESTLINE（完成块的历史关键字）、1192=任务线家族标记（CanInstall 放行同任务线多阶段）。
    if "任务线" in (c.get("text") or ""):
        tags.setdefault(int(GameTag.QUEST), 1)
        tags.setdefault(int(GameTag.QUESTLINE), 1)
        tags.setdefault(1192, 1)
    if c["id"] in QUESTLINE_QUESTS:
        tags.setdefault(int(GameTag["QUEST"]), 1)
    if "overload" in c:
        tags[TAG["overload"]] = int(c["overload"])
    if "spellDamage" in c:
        tags[TAG["spellpower"]] = int(c["spellDamage"])
    if c.get("classes"):                     # 多职业: 每个职业占一位, 第 n 个职业是第 n-1 位
        tags[TAG["multi_class"]] = sum(1 << (int(CardClass[name]) - 1) for name in c["classes"])
    for rune in ("blood", "frost", "unholy"):
        put(rune, (c.get("runeCost") or {}).get(rune))
    put("armor", c.get("armor"))
    put("hero_power", c.get("heroPowerDbfId"))
    return tags


def row(zh: dict, en: dict | None) -> dict:
    text = (en or {}).get("text") or ""
    out = {"id": zh["id"], "dbf": zh["dbfId"],
           "name": (en or {}).get("name") or zh.get("name") or "", "text": text,
           "textHash": hashlib.sha256(text.encode("utf-8")).hexdigest()[:16],
           **fingerprints(zh, en),
           "tags": [list(pair) for pair in sorted(to_tags(zh).items())]}
    refs = sorted({int(GameTag[name]) for name in zh.get("referencedTags") or []})
    if refs:
        out["refs"] = [[tag, 1] for tag in refs]
    return out


def load(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def facts_index(path: Path) -> tuple[dict[str, dict], dict[str, str], dict[str, int]]:
    """自带定义文件 → (id → 标签, id → 文本, id → dbf)。快照行是私有衍生物, 不在卡表里。"""
    if not path.is_file():
        raise FileNotFoundError(path)
    tags, text, dbf = {}, {}, {}
    for _, r in definitions(base=path).values():
        tags[r["id"]] = {int(k): int(v) for k, v in r["tags"]}
        text[r["id"]] = r.get("text", "")
        dbf[r["id"]] = int(r.get("dbf") or 0)
    return tags, text, dbf


def pool_ids(pool: dict) -> list[str]:
    """对手池里每个原型的 card_ids: 全部版本的牌表 + 副牌组里的牌 + 小样本原型的近似卡池。"""
    return [cid for a in pool["archetypes"] for cid in a["card_ids"]]


def read_ids(paths: list[Path]) -> list[str]:
    ids: list[str] = []
    for path in paths:
        for line in path.read_text(encoding="utf-8").splitlines():
            line = line.split("#", 1)[0].strip()
            if line:
                ids.append(line)
    return ids


def write(path: Path, meta: str, source: str, sha: str, rows: list[dict]) -> None:
    head = json.dumps({"schemaVersion": 1, "meta": meta, "cards": [],
                       "overlay": {"schemaVersion": 1, "sourceBuild": source, "exportSha256": sha}},
                      ensure_ascii=False)
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="\n") as f:
        f.write(head[:-2] + ', "cards": [\n')      # 一行一张卡, 便于逐卡看改动
        f.write(",\n".join(json.dumps(r, ensure_ascii=False) for r in rows))
        f.write("\n]}}\n")


def write_alias(path: Path, source: str, sha: str, rows: list[dict]) -> None:
    head = json.dumps({"schemaVersion": 1, "meta": "league-aliases",
                       "sourceBuild": source, "sourceSha256": sha}, ensure_ascii=False)
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="\n") as f:
        f.write(head[:-1] + ', "aliases": [\n')    # 一行一个别名, 便于逐条看改动
        f.write(",\n".join(json.dumps(r, ensure_ascii=False) for r in rows))
        f.write("\n]}\n")


def alias_rows(zh: dict, en: dict, known_tags: dict, known_text: dict, known_dbf: dict) -> tuple[list[dict], list[str]]:
    """卡表 → (别名行, 放弃原因)。负责人 2026-12-18 定: 硬币、皮肤英雄、皮肤技能在引擎里归一为正主一张卡。

    规则(每条都要过, 过不了的留在放弃清单里说明原因):
      硬币     名字是 The Coin 的法术, 英文文本与 GAME_005 一致 → GAME_005。
      皮肤英雄 set 是 HERO_SKINS 的英雄, 按职业归属到基础英雄(HERO_01..HERO_11)。
      皮肤技能 set 是 HERO_SKINS 的英雄技能, 英文文本与其职业正主技能一致 → 正主技能。
    文本一致是安全门: 文本不同的技能是功能变体(变形/升级类, 比如 AT_132_DRUIDa 的 Dire Shapeshift),
    文本不同的硬币有额外效果(JAIL_504t 三枚阵营硬币)——都不归一, 照旧是自己的卡。
    皮肤技能的正主发 dbf(canonicalDbf = 自带文件里基础英雄的 hero_power 标签值), 不发 ID——引擎注册表
    的老卡 ID 和卡表不同(战士 CS2_102、牧师 CS1h_001 这类), 装载时由引擎用自己的 FromAssetId 按这个
    dbf 解析出真正装给英雄的那张(Loader/CardAliases.cs, proof card-aliases)。
    """
    def same_text(a: str, b: str) -> bool:
        return norm_text(a or "") == norm_text(b or "")

    base_rows = [c for c in en.values() if c.get("type") == "HERO" and c.get("collectible")
                 and re.fullmatch(r"HERO_\d\d", c["id"])]
    bases = {}                                  # 职业 → 基础英雄 id
    for c in base_rows:
        cls = c.get("cardClass")
        if cls in bases:
            raise SystemExit(f"基础英雄不唯一: {cls} 有 {bases[cls]} 和 {c['id']} 两张 collectible 英雄")
        bases[cls] = c["id"]

    base_power_dbf = {}                         # 基础英雄 id → 正主技能的 dbf(自带文件里 hero_power 标签的值)
    dbf_to_en = {c["dbfId"]: c for c in en.values()}
    engine_by_dbf = {}                          # dbf → 引擎注册表里的卡 ID（自带定义文件反查；同 dbf 取先登记的）
    for eid, d in known_dbf.items():
        engine_by_dbf.setdefault(d, eid)
    for hero_id, tags in known_tags.items():
        if not re.fullmatch(r"HERO_\d\d", hero_id):
            continue
        asset = tags.get(TAG["hero_power"])
        row_en = dbf_to_en.get(asset)
        if row_en is not None and row_en.get("type") == "HERO_POWER" and bases.get(row_en.get("cardClass")) == hero_id:
            base_power_dbf[hero_id] = asset

    rows, left = [], []
    coin = en.get("GAME_005")
    for c in en.values():
        if c.get("type") == "SPELL" and c.get("name") == "The Coin" and c["id"] != "GAME_005":
            z = zh.get(c["id"])
            if z is None or z["dbfId"] != c["dbfId"]:
                left.append(f"{c['id']}: 中英文卡表对不上")
            elif not same_text(c.get("text"), coin.get("text")):
                left.append(f"{c['id']}: 文本与 GAME_005 不同, 是功能硬币")
            else:
                rows.append({"id": c["id"], "dbf": c["dbfId"], "canonical": "GAME_005"})
    for c in en.values():
        if c.get("set") != "HERO_SKINS" and c.get("type") != "HERO_POWER":
            continue
        if c.get("type") == "HERO":
            base = bases.get(c.get("cardClass"))
            if base is None:
                left.append(f"{c['id']}: 职业没有基础英雄")
            elif c["id"] != base:
                z = zh.get(c["id"])
                if z is None or z["dbfId"] != c["dbfId"]:
                    left.append(f"{c['id']}: 中英文卡表对不上")
                else:
                    rows.append({"id": c["id"], "dbf": c["dbfId"], "canonical": base})
        elif c.get("type") == "HERO_POWER":
            hero_id = bases.get(c.get("cardClass"))
            asset = base_power_dbf.get(hero_id)
            table_id = dbf_to_en.get(asset, {}).get("id") if asset is not None else None
            canonical_text = en[table_id].get("text") if table_id in en else known_text.get(table_id, "")
            if c.get("set") != "HERO_SKINS":
                # 皮肤集之外的两类归一（2026-12-19 重演库的探针报出的三张，2026-12-19 补）：
                # - 卡表给基础技能新起的正名 id（HERO_04bp/HERO_09bp，LEGACY 系）：引擎注册表同一个 dbf
                #   挂的还是老卡（CS2_101/CS1h_001），别名发 canonicalDbf 让引擎按 dbf 解析到正主。
                #   门：引擎按这个 dbf 反查得到的另一张卡，Type/Cost 与卡表行一致（dbf 是身份、费用防串）。
                # - 别的系列里与正主文本、费用一致的纯画法变体（CS2_102_H3）：照皮肤技能同一条文本门，
                #   再加费用一致。文本或费用不同的照旧是自己的卡（功能变体不归一），不进放弃清单——
                #   这一支是兜底归一，不是皮肤清单。
                if asset is None or table_id is None:
                    continue
                engine_id = engine_by_dbf.get(asset)
                engine_row = known_tags.get(engine_id, {}) if engine_id is not None else {}
                if c["id"] == table_id:
                    if (engine_id is not None and engine_id != c["id"]
                            and engine_row.get(TAG["type"]) == 10        # CardType.HERO_POWER
                            and engine_row.get(TAG["cost"]) == c.get("cost")):
                        rows.append({"id": c["id"], "dbf": c["dbfId"], "canonical": table_id, "canonicalDbf": asset})
                elif (c.get("cost") == en[table_id].get("cost") and same_text(c.get("text"), canonical_text)
                        and c["id"] in zh and zh[c["id"]]["dbfId"] == c["dbfId"]):
                    rows.append({"id": c["id"], "dbf": c["dbfId"], "canonical": table_id, "canonicalDbf": asset})
                continue
            if asset is None:
                left.append(f"{c['id']}: 职业没有已知的基础技能")
            elif c["id"] == table_id:
                pass                                    # 卡表名下正主自己, 不是别名
            elif not same_text(c.get("text"), canonical_text):
                left.append(f"{c['id']}: 文本与正主技能不同, 是功能变体")
            else:
                z = zh.get(c["id"])
                if z is None or z["dbfId"] != c["dbfId"]:
                    left.append(f"{c['id']}: 中英文卡表对不上")
                else:
                    # canonical 只是留档显示; 引擎按 canonicalDbf 用自己的 FromAssetId 解析(上游客架 ID 不一样)
                    rows.append({"id": c["id"], "dbf": c["dbfId"], "canonical": table_id or "", "canonicalDbf": asset})
    rows.sort(key=lambda r: r["id"])
    return rows, left


def refreshed_row(row: dict, cid: str, zh: dict, en: dict) -> dict | None:
    """基文件的一行 → 刷新成卡表值的一行; 与卡表一致时返回 None。

    差异口径与上面的「引擎行 ≠ 卡表行」报告同一把尺: 数值标签(扩展包 183 之外)或归一化文本不一样才刷新,
    只差排版/未变名的行不动。对齐运行时曾经的校正合并(Loader/LeagueFacts.Correct, 2026-12-21 已删):
      标签 = 原行打底、卡表标签覆盖; 扩展包(183)不动——引擎的随机池和模式规则按自己的归属走;
      名字/文本取卡表(英文名和文本, 与 wild.json 行同一规则); textHash 随文本重算;
      refs 整体换成卡表的 referencedTags(卡表没有就删字段); fp 记下这一版卡表指纹。
    reqs/entourage/originalId/snapshot 等引擎自有字段原样保留。
    """
    current = to_tags(zh[cid])
    old = {int(k): int(v) for k, v in row["tags"]}
    tags = dict(old)
    for tag, value in current.items():
        if tag != TAG["set"]:
            tags[tag] = value
    name = (en.get(cid) or {}).get("name") or zh[cid].get("name") or ""
    text = (en.get(cid) or {}).get("text") or ""
    refs = [[tag, 1] for tag in sorted({int(GameTag[n]) for n in zh[cid].get("referencedTags") or []})]
    tags_changed = any(old.get(tag, 0) != value for tag, value in current.items() if tag != TAG["set"])
    text_changed = norm_text(row.get("text") or "") != norm_text(text)
    versions = fingerprints(zh[cid], en.get(cid))
    if not (tags_changed or text_changed or (row.get("fp") and row["fp"] != versions["fp"])):
        return None
    out = {key: row[key] for key in row if key not in ("name", "text", "textHash", "tags", "refs", "fp")}
    if name:
        out["name"] = name
    if text:
        out["text"] = text
        out["textHash"] = hashlib.sha256(text.encode("utf-8")).hexdigest()[:16]
    out.update(versions)
    out["tags"] = [list(pair) for pair in sorted(tags.items())]
    if refs:
        out["refs"] = refs
    # 键按行的常规次序排(先原有键、再新增键; 重建时丢掉的键——比如卡表不再带 refs——不回来), 与文件的机器行式一致。
    ordered = {}
    for key in ("id", "dbf", "name", "text", "textHash", "fp", "behaviorFp", "statsFp", "tags", "refs",
                "reqs", "entourage", "originalId", "originalDbf", "snapshot"):
        if key in out:
            ordered[key] = out[key]
    for key in row:
        if key in out:
            ordered.setdefault(key, out[key])
    return ordered


def refresh_stats(path: Path, ids: set[str], zh: dict, en: dict) -> int:
    """按已核对的 ID 仅更新面板。旧卡没有行为基线时不能补签当前文本。"""
    index = definitions(base=path)
    updates = {}
    for cid in sorted(ids):
        if cid not in index or cid not in zh or cid not in en:
            raise ValueError(f"{cid}: missing public base row or source")
        row = index[cid].row
        source = zh[cid]
        if any(table[cid]["dbfId"] != row["dbf"] for table in (zh, en)) or source_numbers(source) != source_numbers(en[cid]):
            raise ValueError(f"{cid}: bilingual identity or stats mismatch")
        if norm_text(row.get("text")) != norm_text(en[cid].get("text")):
            raise ValueError(f"{cid}: effect text changed, review behavior first")
        versions = fingerprints(source, en[cid])
        if row.get("fp") and versions["behaviorFp"] != row.get("behaviorFp"):
            raise ValueError(f"{cid}: effect fingerprint changed")
        tags = dict(row["tags"])
        for key, value in zip((48, 47, 45), source_numbers(source)):
            ids_to_write = [key]
            if key == 45 and source["type"] == "WEAPON" and 187 in tags:
                ids_to_write = [187, 45] if 45 in tags else [187]
            for tag in ids_to_write:
                if tags.get(tag, 0) != value:
                    tags[tag] = value
        if "armor" in source:
            tags[TAG["armor"]] = source["armor"]
        updated = {**row, "tags": [list(pair) for pair in tags.items()]}
        if row.get("fp"):
            updated.update(versions)
        if engine_numbers(updated) != source_numbers(source):
            raise ValueError(f"{cid}: inconsistent health or durability")
        if updated != row:
            updates[cid] = updated
    write_base_rows(path, updates)
    return len(updates)


def split_fingerprints(path: Path, zh: dict, en: dict) -> int:
    """只升级可由本地双语源表复现的旧行，不借迁移确认任何新补丁。"""
    updates = {}
    for cid, entry in definitions(base=path).items():
        row = entry.row
        if not row.get("fp"):
            continue
        if cid not in zh or cid not in en or any(source[cid]["dbfId"] != row["dbf"] for source in (zh, en)):
            raise ValueError(f"{cid}: source identity mismatch")
        versions = fingerprints(zh[cid], en[cid])
        if any(key in row and row[key] != value for key, value in versions.items()):
            raise ValueError(f"{cid}: stale fingerprint, review before migration")
        if versions.items() <= row.items():
            continue
        updates[cid] = {**row, **versions}
    write_base_rows(path, updates)
    return len(updates)


def refresh_base(path: Path, wanted: set[str], zh: dict, en: dict) -> int:
    """基文件刷新: wanted 里与卡表不一致的行, 原位写成卡表值。只改写有差异的行, 其余行逐字节不动。

    基文件不改手(AGENTS.md): 行由本工具重生成, 刷新过的行带 fp, 引擎装载记进 FactsVersion,
    league-versions / carddb stale / league-facts 的数据一致断言都认它。写完重读一遍, 再查一次
    差异, 必须为零才返回。
    """
    doc = load(path)
    updates: dict[str, dict] = {}
    for rows in (doc.get("cards") or [], (doc.get("overlay") or {}).get("cards") or []):
        for r in rows:
            cid = r.get("id")
            if isinstance(cid, str) and cid in wanted and cid in zh and not r.get("snapshot"):
                fresh = refreshed_row(r, cid, zh, en)
                if fresh is not None:
                    updates[cid] = fresh
    if not updates:
        print(f"{path}: 基文件刷新 0 行(全部与卡表一致)")
        return 0
    write_base_rows(path, updates)
    after = definitions(base=path)
    again = [cid for cid in updates if refreshed_row(after[cid].row, cid, zh, en) is not None]
    if again:
        raise SystemExit(f"{path}: 刷新后仍有 {' '.join(again[:8])} 与卡表不一致")
    print(f"{path}: 基文件刷新改写 {len(updates)} 行(扩展包 183、行为字段不动, 刷新过的行带 fp)")
    return len(updates)


def write_base_rows(path: Path, updates: dict) -> None:
    if not updates:
        return
    text = path.read_bytes().decode("utf-8")
    if "\r" in text:
        raise SystemExit(f"{path}: 基文件刷新要求 LF 行尾")
    out_lines, written = [], set()
    for line in text.split("\n"):
        row = None
        if line.startswith('{"id"'):
            try:
                row = json.loads(line.rstrip(","))
            except ValueError:
                row = None
        if isinstance(row, dict) and not row.get("snapshot") and row.get("id") in updates:
            if row["id"] in written:
                raise ValueError(f"duplicate public row: {row['id']}")
            written.add(row["id"])
            out_lines.append(json.dumps(updates[row["id"]], ensure_ascii=False, separators=(",", ":"))
                             + ("," if line.endswith(",") else ""))
        else:
            out_lines.append(line)
    if written != updates.keys():
        raise ValueError(f"missing public rows: {sorted(updates.keys() - written)}")
    from league.cards import _atomic_write_bytes
    _atomic_write_bytes(path, "\n".join(out_lines).encode("utf-8"))


_IN_PLACE = object()            # --refresh-base 不带路径: 改写 --facts 本身


def main() -> int:
    root = Path(__file__).resolve().parents[1]          # 仓库根目录; 默认路径都相对它
    source = root / "facts" / "league" / "source"
    ap = argparse.ArgumentParser(description="从 HearthstoneJSON 卡表生成联赛用的卡牌定义")
    ap.add_argument("--cards", type=Path, default=source / "cards.zh.json", help="中文卡表")
    ap.add_argument("--en", type=Path, default=source / "cards.en.json", help="同一来源的 enUS 卡表(取名字和文本)")
    ap.add_argument("--pool", type=Path, nargs="*", default=[root / "data" / "league" / "wild-meta-2026-12.json"],
                    help="对手池 JSON(可多个)")
    ap.add_argument("--ids", type=Path, nargs="*", default=[root / "facts" / "league" / "tokens.txt"],
                    help="补充卡牌 ID 清单(默认 facts/league/tokens.txt, 有行为的卡用到的衍生物)")
    ap.add_argument("--facts", type=Path, default=root / "facts" / "violet-hold-2026-09.json",
                    help="引擎自带的定义文件; 差异报告和基文件刷新都读它")
    ap.add_argument("--out", type=Path, default=root / "facts" / "league" / "wild.json")
    ap.add_argument("--refresh-base", type=Path, nargs="?", const=_IN_PLACE, default=None,
                    help="把基文件里与卡表不一致的行写成卡表值; 带路径=写到那里, 缺省就改写 --facts 本身")
    ap.add_argument("--alias-out", type=Path, default=root / "facts" / "league" / "aliases.json",
                    help="别名表(硬币印制版/皮肤英雄/皮肤技能 → 正主); 引擎 Loader/CardAliases.cs 读入")
    ap.add_argument("--meta", default="league-wild")
    ap.add_argument("--source", default="hearthstonejson/latest", help="写进 overlay.sourceBuild 的来源标记")
    ap.add_argument("--split-fingerprints", action="store_true", help="校验并拆分基文件已有的总指纹")
    ap.add_argument("--refresh-stats", nargs="+", metavar="ID", help="单独更新指定基础卡的面板，文本变化时拒绝整批")
    args = ap.parse_args()

    zh = {c["id"]: c for c in load(args.cards)}
    en = {c["id"]: c for c in load(args.en)}
    if args.refresh_stats:
        if args.split_fingerprints or args.refresh_base is not None:
            ap.error("--refresh-stats must run separately")
        print(f"基文件更新面板 {refresh_stats(args.facts, set(args.refresh_stats), zh, en)} 行")
        return 0
    wanted = read_ids(args.ids)
    for p in args.pool:
        wanted += pool_ids(load(p))
    seen: set[str] = set()
    wanted = [i for i in wanted if i not in seen and not seen.add(i)]     # 去重保序

    bad = [i for i in wanted if i not in zh]
    if bad:
        print(f"卡表里没有 {len(bad)} 个 ID: {' '.join(bad)}", file=sys.stderr)
        return 1
    no_en = [i for i in wanted if i not in en]
    wrong = [i for i in wanted if i in en and en[i]["dbfId"] != zh[i]["dbfId"]]
    if no_en or wrong:
        print(f"中英文卡表对不上: 英文版缺 {len(no_en)} 张({' '.join(no_en[:8])}), "
              f"编号不同 {len(wrong)} 张({' '.join(wrong[:8])})", file=sys.stderr)
        return 1

    known_tags, known_text, known_dbf = facts_index(args.facts) if args.facts else ({}, {}, {})
    new, drifted = [], []
    for cid in sorted(wanted, key=lambda i: (to_tags(zh[i])[TAG["set"]], zh[i]["dbfId"])):
        r = row(zh[cid], en[cid])
        if not r["name"]:
            print(f"{cid} 没有名字, 引擎拒绝加载", file=sys.stderr)
            return 1
        if cid not in known_tags:
            new.append(r)
            continue
        current = {int(k): int(v) for k, v in r["tags"]}
        old = known_tags[cid]
        # 扩展包标签(183)不动: 引擎把它们记在经典/核心系列, 随机池和模式规则按自己的归属走
        # (与基文件刷新同一口径——183 之外的名字/文本/数值都以卡表为准)。
        diff = [tag for tag, value in current.items() if old.get(tag, 0) != value and tag != TAG["set"]]
        text_changed = norm_text(r["text"]) != norm_text(known_text[cid])
        if diff or text_changed:
            drifted.append((cid, diff, text_changed))
            print(f"  引擎行≠卡表行 {cid}: {'数值 ' + ','.join(map(str, diff)) if diff else ''}"
                  f"{' 文本不同' if text_changed else ''}")

    sha = hashlib.sha256(args.cards.read_bytes()).hexdigest()
    if args.split_fingerprints:
        print(f"基文件拆分指纹 {split_fingerprints(args.facts, zh, en)} 行")
    write(args.out, args.meta, args.source, sha, new)
    print(f"{args.out}: 新增 {len(new)} 张")
    if drifted:
        print(f"引擎行 ≠ 卡表行 {len(drifted)} 张(其中文本不同 "
              f"{sum(1 for _, _, t in drifted if t)} 张)——基文件刷新: "
              f"python tools/gen_league_facts.py --refresh-base")
    if args.refresh_base is not None:
        refresh_base(args.facts if args.refresh_base is _IN_PLACE else args.refresh_base, set(wanted), zh, en)
    if args.alias_out:
        alias_out, left_out = alias_rows(zh, en, known_tags, known_text, known_dbf)
        write_alias(args.alias_out, args.source, sha, alias_out)
        print(f"{args.alias_out}: 别名 {len(alias_out)} 条(硬币/皮肤英雄/皮肤技能 → 正主, 规则见脚本)")
        if left_out:
            print(f"  没归一 {len(left_out)} 条: {'; '.join(left_out[:8])}"
                  + (f" … 共 {len(left_out)} 条" if len(left_out) > 8 else ""))
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
