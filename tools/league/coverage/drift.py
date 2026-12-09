"""引擎里已实现的旧卡 vs 当前官方定义(hsdata): 逐 Tag / 文本比对, 找出数值或文案过期的卡。

用法: python -I drift.py <CardDefs.xml> <engine.json> <out.txt>
只比数值类 Tag 和文本; 行为是否过期要看脚本(文本变了 = 候选)。
"""
import json
import re
import sys
import xml.etree.ElementTree as ET
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
defs, engine_path, out_path = sys.argv[1:4]
E = json.load(open(engine_path, encoding="utf-8"))

NUMERIC = {48: "COST", 47: "ATK", 45: "HEALTH", 187: "DURABILITY", 200: "CARDRACE", 1635: "SPELL_SCHOOL",
           202: "CARDTYPE", 199: "CLASS", 190: "TAUNT", 194: "DIVINE_SHIELD", 164: "WINDFURY", 217: "DEATHRATTLE",
           218: "BATTLECRY", 220: "COMBO", 239: "SPELLPOWER", 189: "STEALTH", 208: "FREEZE", 240: "LIFESTEAL",
           196: "RUSH", 197: "CHARGE", 215: "OVERLOAD", 362: "AURA", 219: "SECRET", 443: "CHOOSE_ONE", 114: "ELITE",
           791: "RUSH2", 685: "LIFESTEAL?", 267: "IMMUNE", 363: "POISONOUS", 220: "COMBO"}
SKIP_TEXT_REWRITE = set()      # 引擎明说"按当前客户端文本重写"的卡, 文本不同不算


def norm(s: str) -> str:
    s = re.sub(r"<[^>]+>|[\n\r]", " ", s or "")
    return re.sub(r"\s+", " ", s).strip()


H = {}
for _, e in ET.iterparse(defs):
    if e.tag != "Entity":
        continue
    cid = e.get("CardID")
    if cid in E:
        tags = {}
        for t in e.findall("Tag"):
            v = t.get("value")
            if v is not None:
                tags[int(t.get("enumID"))] = int(v)
        n = e.find("Tag[@enumID='185']/enUS")
        x = e.find("Tag[@enumID='184']/enUS")
        H[cid] = (tags, n.text if n is not None else "", x.text if x is not None else "")
    e.clear()

out = []
p = out.append
num_diff, text_diff, missing = [], [], []
for cid, e in E.items():
    if not e["implemented"] or cid not in H:
        if cid not in H:
            missing.append(cid)
        continue
    tags, name, text = H[cid]
    et = {int(k): v for k, v in e["tags"].items()}
    diffs = []
    for tag, label in NUMERIC.items():
        a, b = tags.get(tag, 0), et.get(tag, 0)
        # 武器的 tag 45 在旧定义里当耐久用(引擎 overlay 口径)
        if tag == 45 and tags.get(202) == 7 and 187 not in tags:
            continue
        if tag == 187 and 187 not in tags and tags.get(202) == 7:
            b2 = et.get(45, 0)
            if b2 != tags.get(45, 0):
                diffs.append(f"{label}: hsdata={tags.get(45, 0)} engine={b2}")
            continue
        if a != b:
            diffs.append(f"{label}: hsdata={a} engine={b}")
    if diffs:
        num_diff.append((cid, e["Name"], diffs))
    ht = norm(text).replace(" ", "")
    etext = norm(e["Text"]).replace(" ", "")
    if ht != etext and not (ht == "" and etext == ""):
        text_diff.append((cid, e["Name"], norm(text)[:110], norm(e["Text"])[:110]))

p(f"engine cards dumped: {len(E)}  implemented & compared: {len(E) - len(num_diff) - len(text_diff) + len(set(x[0] for x in num_diff) | set(x[0] for x in text_diff))}")
p(f"not in CardDefs: {missing}")
p(f"numeric tag differences: {len(num_diff)} cards; text differences: {len(text_diff)} cards")
p("")
p("== numeric tag differences ==")
for cid, name, d in num_diff:
    p(f"  {cid:22s} {name[:26]:26s} {'; '.join(d)}")
p("")
p("== text differences (behaviour candidates) ==")
for cid, name, a, b in sorted(text_diff, key=lambda x: x[1]):
    p(f"  {cid:22s} {name[:24]:24s}\n      hsdata: {a}\n      engine: {b}")
open(out_path, "w", encoding="utf-8").write("\n".join(out))
print("num_diff", len(num_diff), "text_diff", len(text_diff), "missing", len(missing))
