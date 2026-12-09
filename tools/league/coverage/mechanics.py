"""缺的卡都用到了哪些机制: 汇总 hsdata 定义里的 Tag 和文本关键词, 并对照引擎的 GameTag 枚举。

用法: python -I mechanics.py <CardDefs.xml> <cards.tsv> <GameTag.cs> <out.txt>
"""
import re
import sys
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict

sys.stdout.reconfigure(encoding="utf-8")
defs_path, tsv_path, gametag_cs, out_path = sys.argv[1:5]

lines = [l.rstrip("\n").split("\t") for l in open(tsv_path, encoding="utf-8")]
R = [dict(zip(lines[0], r)) for r in lines[1:]]
games = {r["id"]: int(r["games"]) for r in R}
want = {r["id"] for r in R if r["status"] != "impl"}

enum = {}
src = open(gametag_cs, encoding="utf-8-sig").read()
block = src[src.index("enum GameTag"):]
block = block[:block.index("public enum", 1)]        # 只取 GameTag 这一段(数字在别的枚举里会重)
for m in re.finditer(r"^\s*(\w+)\s*=\s*(-?\d+)", block, re.M):
    enum[int(m.group(2))] = m.group(1)

TYPES = {3: "HERO", 4: "MINION", 5: "SPELL", 7: "WEAPON", 39: "LOCATION", 10: "HERO_POWER", 33: "BATTLEFIELD"}
card_tags, card_text, card_name, card_type = {}, {}, {}, {}
for _, e in ET.iterparse(defs_path):
    if e.tag != "Entity":
        continue
    cid = e.get("CardID")
    if cid in want:
        card_tags[cid] = {int(t.get("enumID")): (int(t.get("value")) if t.get("value") is not None else t.get("type"))
                          for t in e.findall("Tag")}
        n = e.find("Tag[@enumID='185']/enUS")
        t = e.find("Tag[@enumID='184']/enUS")
        card_name[cid] = n.text if n is not None else ""
        card_text[cid] = re.sub(r"\s+", " ", (t.text or "")) if t is not None else ""
        card_type[cid] = card_tags[cid].get(202)
    e.clear()

found = sorted((i for i in want if i in card_tags), key=lambda i: -games[i])
out = []
p = out.append
p(f"missing cards: {len(want)}  found in CardDefs: {len(found)}  not found: {sorted(want - set(found))}")
p("types: " + ", ".join(f"{TYPES.get(k, k)}={v}" for k, v in sorted(Counter(card_type[i] for i in found).items())))

tag_cards = defaultdict(list)
for i in found:
    for t in card_tags[i]:
        tag_cards[t].append(i)
p("")
p("== every tag used by the missing cards (cards using it; engine enum name) ==")
for t, ids in sorted(tag_cards.items(), key=lambda kv: -len(kv[1])):
    p(f"  {t:5d} {len(ids):4d}  {enum.get(t, '<NOT IN ENGINE ENUM>')}")

KEYWORDS = ["Tradeable", "Questline", "Quest", "Secret", "Colossal", "Titan", "Forge", "Excavat", "Infuse", "Dredge",
            "Quickdraw", "Honorable Kill", "Rush", "Taunt", "Divine Shield", "Windfury", "Lifesteal", "Reborn",
            "Deathrattle", "Battlecry", "Combo", "Spell Damage", "Overload", "Choose One", "Choose", "Discover",
            "Dormant", "Frenzy", "Magnetize", "Immune", "Freez", "Poison", "Imbue", "Starship", "Terran", "Zerg",
            "Protoss", "Elemental", "Undead", "Demon", "Beast", "Pirate", "Murloc", "Dragon", "Naga", "Mech",
            "Hero Power", "Replace", "Equip", "[Cc]ast", "discard", "[Dd]raw", "[Ss]ummon", "[Dd]estroy", "this game",
            "[Ii]f you (have|control|hold)", "[Ww]hile", "[Aa]fter", "Whenever", "[Tt]rigger", "[Cc]opy", "shuffle",
            "deck", "hand", "Mana Crystal", "[Tt]ransform", "[Rr]eturn", "[Rr]andom", "[Aa]ttack", "[Dd]amage",
            "[Hh]eal|Restore", "[Ss]ilence", "[Ff]reeze", "[Cc]ost", "twice", "[Ss]tack|cast .* instead",
            "battleground| minion that dies|died", "[Ee]xcess|leftmost|rightmost|adjacent", "top|bottom"]
p("")
p("== text keywords (missing cards whose text matches) ==")
for kw in KEYWORDS:
    n = sum(1 for i in found if re.search(r"\b" + kw, card_text[i]) or re.search(kw, card_text[i]))
    if n:
        p(f"  {kw:32s} {n:3d}")

p("")
p("== per card (by weighted games): id | type | mechanics tags | text ==")
SKIP = {183, 185, 184, 351, 342, 199, 200, 202, 203, 321, 45, 46, 47, 48, 187, 144, 145, 1635}
for i in found:
    me = sorted((t for t in card_tags[i] if t not in SKIP), key=lambda t: -len(tag_cards[t]))
    p(f"  {i:22s} {card_name[i][:26]:26s} | {TYPES.get(card_type[i], card_type[i]):8s} | "
      f"{' '.join(enum.get(t, '#' + str(t)) for t in me)[:60]:60s} | {card_text[i][:170]}")
open(out_path, "w", encoding="utf-8").write("\n".join(out))
print("cards", len(found), "distinct tags", len(tag_cards))
