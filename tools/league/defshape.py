#!/usr/bin/env python3
"""定义形态普查（2026-12-21 计划 B1'）：扫 CardsGen + Client(非 League) 的每张定义，
按行为形态分类（单任务型/组合型/独特型/unknown），并对 db 文本算「词表候选模式覆盖率」。
输出：统计表到 stdout + 明细 TSV 到 private/audit/defshape.tsv（不入库）。
只读仓库文件，不联网；分不了的响亮标 unknown，不猜。

用法: python -I -B tools/league/defshape.py [--tsv OUT]
"""
import argparse
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CARDSETS = ROOT / "engine" / "SabberStoneCore" / "src" / "CardSets"
LEAGUE = CARDSETS / "Client" / "Sets" / "League"
TEXT_DB = ROOT / "facts" / "league" / "source" / "cards.en.json"

# 单任务型词表候选：这些构造器一个定义里出现一次就算「单任务型」。
SIMPLE = re.compile(
    r"\b(Draw|Damage|DamageRandomTargets|Summon|BuffAttack|BuffCharisma|AddEnchantment|Heal|HealFull|"
    r"Destroy|Transform|Discard|Freeze|Silence|SetGameTag|AddAura|ModifyDurability|Deathrattle|"
    r"AddHandPhase|Reveal|Mill|GainArmor|GainMana|SetMaxMana|Give|Include|Exclude|TempBuff|AddAttack)\w*Task\("
)
ANY_TASK = re.compile(r"\b[A-Z]\w*Task(?:s)?[\.\(]")
# 独特型标志：自由逻辑的痕迹。三个已知误标源都修掉：lambda（=>，条件委托里满是）、
# new Dictionary<PlayReq,...>（指向性法术的出牌要求模板，遍地都是）、注释文本。
COMPLEX_MARK = re.compile(
    r"CustomTask|foreach|for\s*\(|while\s*\(|switch\s*\(|\.Where\(|\.Any\(|\.FirstOrDefault\(|if\s*\(")

# 文本模式（en text 字段）：词表候选能覆盖的描述形态。
TEXT_PATTERNS = [
    r"[Dd]eal( \d+)?( \$\d+)? damage",
    r"[Dd]raw (\d+|a|one|two|three) cards?",
    r"[Ss]ummon( \d+| a| one| two| three)? ",
    r"\+\d+/\+\d+",
    r"[Dd]iscover( a| an)? ",
    r"[Rr]estore( \d+)?( #)? Health",
    r"[Ff]reeze",
    r"[Ss]ilence",
    r"[Dd]estroy",
    r"[Gg]ain \d+ (Armor|Attack|Health)",
    r"[Gg]ain( \d+)? (Armor)",
    r"[Cc]harge\b|[Tt]aunt\b|[Ss]tealth\b|[Dd]ivine [Ss]hield\b|[Ll]ifesteal\b|[Rr]ush\b|[Ww]ind[fF]ury\b",
    r"[Tt]ake \d+ damage",
    r"[Pp]lay(ing)? a( \w+)? card",
    r"[Yy]our (hero|opponent|next|spells|minions)",
]
TEXT_RE = [re.compile(p) for p in TEXT_PATTERNS]


def blocks_from_cardsgen(text):
    """CardsGen：按 cards.Add(" 切块。返回 [(card_id, block_text)]。"""
    out = []
    for m in re.finditer(r'cards\.Add\("([A-Za-z0-9_]+)"', text):
        start = m.start()
        nxt = re.search(r'cards\.Add\("', text[m.end():])
        end = m.end() + (nxt.start() if nxt else len(text) - m.end())
        out.append((m.group(1), text[start:end]))
    return out


CLIENT_DBF = re.compile(r"internal\s+const\s+int\s+DbfId\s*=\s*(\d+)")


def blocks_from_client(text, fallback):
    """Client 一卡一文件：整个文件当一个块；文件里没有卡 id，只有 DbfId 常量——
    返回 (dbfId, block)，文本匹配用 DbfId 对文本库（cards.en.json 的 dbfId 字段）。"""
    m = CLIENT_DBF.search(text)
    return (m.group(1) if m else fallback, text)


def classify(block):
    """返回 (类别, 任务构造数)。分不了给 unknown。"""
    # 剥注释再判：注释里的「if (you have...)」会把简单卡错标成 unique（火球术就这样中过招）。
    block = re.sub(r"//[^\n]*", "", block)
    block = re.sub(r"/\*.*?\*/", "", block, flags=re.S)
    if COMPLEX_MARK.search(block):
        n = len(ANY_TASK.findall(block))
        simple_hits = SIMPLE.findall(block)
        # 有自由逻辑痕迹，但整体只有一个简单任务：仍算单任务型的边缘，归组合更诚实。
        if n == 0 and not simple_hits:
            return ("unknown", 0)
        return ("unique", n)
    n = len(ANY_TASK.findall(block))
    simple_hits = SIMPLE.findall(block)
    if n <= 1 and simple_hits:
        return ("single", n)
    if 2 <= n <= 6 and all(SIMPLE.search(m.group(0)) or re.search(r"\b(ComplexTask|Conditional|SelfCondition|RelaCondition)\b", m.group(0)) for m in ANY_TASK.finditer(block) if False):
        return ("combo", n)
    if 2 <= n <= 6:
        return ("combo", n)
    return ("unique", n)


def text_hit(card_id, texts):
    t = texts.get(card_id, "")
    return any(rx.search(t) for rx in TEXT_RE)


def implemented_ids():
    """引擎已实现的卡 id 全集：CardsGen 的 cards.Add + Client 一卡一文件（文件名/DbfId 常量）+ League 目录。"""
    ids = set()
    for p in sorted(CARDSETS.glob("*.cs")) + sorted((CARDSETS / "Standard").glob("*.cs")):
        ids |= set(re.findall(r'cards\.Add\("([A-Za-z0-9_]+)"', p.read_text(encoding="utf-8-sig", errors="replace")))
    for p in (CARDSETS / "Client").rglob("*.cs"):
        if LEAGUE in p.parents:
            continue
        text = p.read_text(encoding="utf-8-sig", errors="replace")
        m = CLIENT_DBF.search(text)
        if m:
            ids.add(m.group(1))
        ids.add(p.stem)
    for p in LEAGUE.glob("*.cs"):
        ids.add(p.stem)
    return ids


def standard_set_codes():
    """现行标准集合代号（sets.json years + CORE）：狂野随机池不含现行标准，普查时剔除。"""
    sets_path = ROOT / "facts" / "league" / "sets.json"
    codes = {"CORE"}
    if sets_path.exists():
        cfg = json.loads(sets_path.read_text())
        for year in cfg.get("years", []):
            for s in year.get("sets", []):
                codes.add(s.get("code", ""))
        codes.discard("")
    return codes


def census_unimplemented():
    """狂野可收集卡里引擎没实现的：按文本词表分类，回答「多少卡本质简单、可以快速生成」。"""
    db = json.loads(TEXT_DB.read_text())
    cards = [r for r in (db if isinstance(db, list) else db.get("cards", []))
             if isinstance(r, dict) and r.get("collectible")]
    done = implemented_ids()
    skip_sets = standard_set_codes()
    rows = []
    for r in cards:
        cid, set_code = r.get("id") or "", r.get("set") or ""
        if cid in done or set_code in skip_sets:
            continue
        text = r.get("text") or ""
        hits = [p for p, rx in zip(TEXT_PATTERNS, TEXT_RE) if rx.search(text)]
        rows.append((cid, r.get("name") or "", set_code, text, hits))
    print(f"狂野可收集卡（除现行标准）共 {len(rows)} 张引擎未实现（明细 {ROOT / 'private' / 'audit' / 'defshape-unimpl.tsv'}，不入库）")
    from collections import Counter
    hist = Counter()
    for _, _, _, _, hits in rows:
        if not hits:
            hist["<词表未覆盖>"] += 1
        for h in hits:
            hist[h] += 1
    for pat, n in hist.most_common():
        print(f"  {n:4d}  {pat}")
    simple = sum(1 for *_, hits in rows if len(hits) >= 1)
    multi = sum(1 for *_, hits in rows if len(hits) >= 2)
    print(f"  合计: 词表命中 {simple}/{len(rows)}；命中≥2 个模式 {multi}")
    out = ROOT / "private" / "audit" / "defshape-unimpl.tsv"
    out.parent.mkdir(parents=True, exist_ok=True)
    lines = ["id\tname\tset\ttext\tpatterns"] + [
        f"{cid}\t{name}\t{sc}\t{text.replace(chr(9), ' ')}\t{'+'.join(hits)}"
        for cid, name, sc, text, hits in rows]
    out.write_text("\n".join(lines) + "\n")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tsv", default=str(ROOT / "private" / "audit" / "defshape.tsv"))
    ap.add_argument("--unimplemented", action="store_true", help="只跑狂野未实现卡普查（B1' 生成候选面）")
    args = ap.parse_args()
    if args.unimplemented:
        census_unimplemented()
        return

    texts = {}      # 卡 id → text
    dbf_texts = {}  # dbfId → text（Client 文件里没有卡 id，只有 DbfId 常量）
    if TEXT_DB.exists():
        db = json.loads(TEXT_DB.read_text())
        for rec in db if isinstance(db, list) else db.get("cards", []):
            if not isinstance(rec, dict):
                continue
            texts[rec.get("id")] = rec.get("text") or ""
            if rec.get("dbfId") is not None:
                dbf_texts[str(rec["dbfId"])] = rec.get("text") or ""

    defs = []  # (group, id, dbf_id, file, block)
    gen_files = sorted(p for p in CARDSETS.glob("*.cs")) + sorted((CARDSETS / "Standard").glob("*.cs"))
    for p in gen_files:
        for cid, blk in blocks_from_cardsgen(p.read_text(encoding="utf-8-sig", errors="replace")):
            defs.append(("CardsGen", cid, "", p.name, blk))
    client_files = sorted(p for p in (CARDSETS / "Client").rglob("*.cs") if LEAGUE not in p.parents and p != LEAGUE)
    for p in client_files:
        did, blk = blocks_from_client(p.read_text(encoding="utf-8-sig", errors="replace"), p.stem)
        defs.append(("Client", did, did, str(p.relative_to(CARDSETS)), blk))

    stats = {}
    rows = []
    for group, cid, dbf, fname, blk in defs:
        cls, n = classify(blk)
        text = texts.get(cid) or dbf_texts.get(dbf) or ""
        tmatch = any(rx.search(text) for rx in TEXT_RE) if text else None
        stats.setdefault(group, {}).setdefault(cls, 0)
        stats[group][cls] += 1
        rows.append(f"{group}\t{cid}\t{fname}\t{cls}\t{n}\t{tmatch if tmatch is None else int(tmatch)}")

    out = Path(args.tsv)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text("group\tid\tfile\tclass\ttasks\ttext_match\n" + "\n".join(rows) + "\n")

    total = len(defs)
    print(f"定义总数 {total}（明细 {out}，不入库）")
    for group in sorted(stats):
        g = stats[group]
        n = sum(g.values())
        parts = "  ".join(f"{k}={g.get(k, 0)}" for k in ("single", "combo", "unique", "unknown"))
        hits = sum(1 for r in rows if r.split("\t")[0] == group and r.split("\t")[5] == "1")
        known = sum(1 for r in rows if r.split("\t")[0] == group and r.split("\t")[5] != "")
        cov = f"{hits}/{known} ({(hits/known*100 if known else 0):.0f}%)" if known else "-"
        print(f"  {group}: {n}  {parts}  文本词表覆盖 {cov}")
    grand = {}
    for g in stats.values():
        for k, v in g.items():
            grand[k] = grand.get(k, 0) + v
    mech = grand.get("single", 0) + grand.get("combo", 0)
    print(f"  合计: single={grand.get('single',0)} combo={grand.get('combo',0)} "
          f"unique={grand.get('unique',0)} unknown={grand.get('unknown',0)}；机械占比 {mech}/{total} ({mech/total*100:.0f}%)")


if __name__ == "__main__":
    main()
