"""生成联赛用的卡牌定义 —— 数据来自 HearthstoneJSON 的卡表(tools/league/fetch_cards.py 下载并精简)。

SoloStone 自带的 facts/violet-hold-2026-09.json 只有 2019 年及以前的卡和作者做过的 2025-2026
扩展包, 狂野联赛要用的 2020-2024 年的卡没有定义; 另外自带的旧卡有一批数值停在旧版本。本脚本从
卡表生成两份文件, 由引擎在加载自带定义之后合并(Loader/LeagueFacts.cs):

  <out>        引擎里没有的卡: 整张定义(行格式同自带文件的 overlay 行)
  <patch-out>  引擎里已有、但数值或文本与卡表不一致的卡: 按卡表覆盖, 行为沿用原有脚本

数值与身份以中文卡表为准; 英文名字和文本取同一来源的 enUS 版(引擎的 AI 按英文文本识别卡牌
角色)。标签编号用 hearthstone 包里的枚举, 与官方数据一致(2026-12-08 用带名字的 337 个标签核对过)。

    python tools/gen_league_facts.py            # 全部用默认路径, 直接重写 facts/league/ 下的两份文件
    python tools/gen_league_facts.py --cards <cards.zh.json> --en <cards.en.json> \
        --pool <wild-meta.json> [--ids extra.txt ...] [--out <out.json>] [--patch-out <patch.json>]

- 卡表: python tools/league/carddb.py update 下载到 facts/league/source/ 并记下这次更新的差量。
- 每行的 fp 是这张卡在卡表里的版本指纹(league/carddb.py 的 card_version); 卡文件里 [LeagueCard("ID", Version = "…")]
  记的是行为写成时对照的那一版, python tools/league/carddb.py stale 列出对不上的卡。
- 卡牌 ID 来自对手池(全部版本的牌表 + 副牌组 + 近似卡池), 再加 --ids 里的补充(衍生物、英雄技能等)。
- 缺任何一张卡、或中英文两版的编号对不上, 都报错退出, 不悄悄少一张。

卡牌名字、文本和数值归 Blizzard Entertainment 所有, 与 facts/ 里其他文件一样(见 facts/README.md)。
"""
from __future__ import annotations

import argparse
import hashlib
import json
import sys
from pathlib import Path

from hearthstone.enums import CardClass, CardSet, CardType, GameTag, Race, Rarity, SpellSchool

sys.path.insert(0, str(Path(__file__).resolve().parent))

from league.carddb import card_version, norm_text  # noqa: E402  每张卡的版本指纹; 校正时比文本也用它的 norm_text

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
           "fp": card_version(zh, en),      # 版本指纹: 卡文件里 [LeagueCard(... Version = ...)] 记的就是它
           "tags": [list(pair) for pair in sorted(to_tags(zh).items())]}
    refs = sorted({int(GameTag[name]) for name in zh.get("referencedTags") or []})
    if refs:
        out["refs"] = [[tag, 1] for tag in refs]
    return out


def load(path: Path):
    return json.loads(path.read_text(encoding="utf-8"))


def facts_index(path: Path) -> tuple[dict[str, dict], dict[str, str]]:
    """自带定义文件 → (id → 标签, id → 文本)。快照行是私有衍生物, 不在卡表里。"""
    tags, text = {}, {}
    doc = load(path)
    for r in doc["cards"] + doc["overlay"]["cards"]:
        if r.get("snapshot"):
            continue
        tags[r["id"]] = {int(k): int(v) for k, v in r["tags"]}
        text[r["id"]] = r.get("text", "")
    return tags, text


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
                    help="引擎自带的定义文件; 给了才做数值校正")
    ap.add_argument("--out", type=Path, default=root / "facts" / "league" / "wild.json")
    ap.add_argument("--patch-out", type=Path, default=root / "facts" / "league" / "wild-patch.json")
    ap.add_argument("--meta", default="league-wild")
    ap.add_argument("--source", default="hearthstonejson/latest", help="写进 overlay.sourceBuild 的来源标记")
    args = ap.parse_args()

    zh = {c["id"]: c for c in load(args.cards)}
    en = {c["id"]: c for c in load(args.en)}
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

    known_tags, known_text = facts_index(args.facts) if args.facts else ({}, {})
    new, patch, review = [], [], []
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
        # 扩展包标签(183)不动: 经典卡现在归"怀旧"而引擎把它们记在经典/核心系列, 引擎的随机池和
        # 模式规则按自己的归属走, 改了会牵动已有行为。
        diff = [tag for tag, value in current.items()
                if old.get(tag, 0) != value and not (tag == TAG["set"] and tag in old)]
        text_changed = norm_text(r["text"]) != norm_text(known_text[cid])
        if diff or text_changed:
            patch.append(r)
            if text_changed:
                review.append(cid)
            print(f"  校正 {cid}: {'数值 ' + ','.join(map(str, diff)) if diff else ''}"
                  f"{' 文本变了(脚本要复核)' if text_changed else ''}")

    write(args.out, args.meta, args.source, hashlib.sha256(args.cards.read_bytes()).hexdigest(), new)
    print(f"{args.out}: 新增 {len(new)} 张")
    if args.patch_out:
        write(args.patch_out, args.meta, args.source,
              hashlib.sha256(args.cards.read_bytes()).hexdigest(), patch)
        print(f"{args.patch_out}: 校正 {len(patch)} 张, 其中文本有变化、脚本要复核的 {len(review)} 张")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
