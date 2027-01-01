#!/usr/bin/env python3
"""定义形态普查（2026-12-21 计划 B1'）：按单卡路径读取上游定义和特性登记，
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
# 实现集权威 dump（审计项⑧）：引擎运行时 Card.Implemented 的全表 TSV，由
# tests/league/ImplementedDumpProof.cs 落盘。implemented 列严格二值（1/0），无近似分级；
# 本工具没有文本近似回退（R12）：dump 不在就响亮报错并给重建命令。
DUMP = ROOT / "private" / "audit" / "implemented-dump.tsv"
_DUMP_REBUILD = (
    "COPYFILE_DISABLE=1 bash tools/league/container.sh "
    "'SOLOSTONE_DUMP_IMPLEMENTED=private/audit/implemented-dump.tsv "
    "dotnet run -c Release --project tests/league/LeagueProof.csproj -- --implemented-dump-only'"
)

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

# 零代码判定词表：这些关键词引擎只读定义行 tag 走通用路径（嘲/圣盾/吸血/风怒/突袭/潜行/冲锋这类，
# 加同类的 Poisonous/Reborn/Overload/Mega-Windfury），文字里剥掉它们后不剩任何行为句 → 免债。
# 有意的保守面：Overload: (2) 这类带数字的会留残数归行为债，宁多收债不虚放行。
KEYWORD_WORDS = [
    "taunt", "divine shield", "lifesteal", "windfury", "mega windfury", "rush",
    "stealth", "charge", "poisonous", "reborn", "overload",
]
_REM_NONWORD = re.compile(r"\W+", re.UNICODE)


def clean_text(t):
    """TSV 安全的单行文本：\n/\r/\t 一律折成空格（修 unimpl 明细一张卡占多行的缺陷）。"""
    return re.sub(r"[\t\r\n]+", " ", t)


def zero_code_verdict(text):
    """返回 'zero-code'（免债）或 'behavior-debt'（生成面）：剥 <b> 等标签后剩余文字
    为空、或仅剩 KEYWORD_WORDS 里的关键词名 → 零代码；任何行为句都是行为债。"""
    t = re.sub(r"[-—–]", " ", re.sub(r"<[^>]+>", "", text))
    rem = _REM_NONWORD.sub(" ", t).strip()
    if not rem:
        return "zero-code"
    for kw in KEYWORD_WORDS:
        rem = re.sub(rf"(?i)\b{kw.replace(' ', chr(92) + 's+')}\b", " ", rem)
    return "zero-code" if not _REM_NONWORD.sub(" ", rem).strip() else "behavior-debt"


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
    """引擎已实现卡 id 全集（权威源：dump 里 implemented==1 的行，判定二值）。
    dump 不在就响亮报错并给重建命令，不静默回退文本近似（R12）。"""
    if not DUMP.exists():
        raise SystemExit(
            f"implemented-dump.tsv 不存在（{DUMP}）：实现集只认引擎权威 dump，没有文本近似回退。\n"
            f"容器里重建：\n  {_DUMP_REBUILD}\n然后重跑本命令。")
    ids = set()
    with DUMP.open(encoding="utf-8") as fh:
        header = fh.readline().rstrip("\n").split("\t")
        if header[:2] != ["id", "implemented"]:
            raise SystemExit(f"{DUMP} 的表头是 {header[:2]}，不是 id/implemented：请重新 dump（命令见下）。\n"
                             f"  {_DUMP_REBUILD}")
        for line in fh:
            row = line.rstrip("\n").split("\t")
            if len(row) >= 2 and row[0] and row[1] == "1":
                ids.add(row[0])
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
    """狂野可收集卡（除现行标准）的最终判定，二值（审计项⑧口径，不许近似中间态）：
    「无需动」（引擎 dump 已实现 ∨ 零代码白板）∨「未实现」。词表命中只是诊断列，不构成第三种判定态。
    两个判定源分开报、不混：实现与否来自引擎权威 dump（Card.Implemented）；零代码白板来自定义行
    文字的确定性函数（zero_code_verdict），不是引擎状态近似。"""
    db = json.loads(TEXT_DB.read_text())
    cards = [r for r in (db if isinstance(db, list) else db.get("cards", []))
             if isinstance(r, dict) and r.get("collectible")]
    done = implemented_ids()
    skip_sets = standard_set_codes()
    pool = [r for r in cards if (r.get("set") or "") not in skip_sets]
    n_done = sum(1 for r in pool if (r.get("id") or "") in done)
    rows = []
    for r in pool:
        cid, set_code = r.get("id") or "", r.get("set") or ""
        if cid in done:
            continue
        text = clean_text(r.get("text") or "")
        hits = [p for p, rx in zip(TEXT_PATTERNS, TEXT_RE) if rx.search(text)]
        rows.append((cid, clean_text(r.get("name") or ""), set_code, text, hits))
    print(f"狂野可收集卡（除现行标准）共 {len(pool)} 张；实现判定来自引擎权威 dump（二值）："
          f"已实现 {n_done} 张 → 无需动（明细 {ROOT / 'private' / 'audit' / 'defshape-unimpl.tsv'}，不入库）")
    from collections import Counter
    hist = Counter()
    for _, _, _, _, hits in rows:
        if not hits:
            hist["<词表未覆盖>"] += 1
        for h in hits:
            hist[h] += 1
    print("  词表命中（诊断列，不构成判定）:")
    for pat, n in hist.most_common():
        print(f"  {n:4d}  {pat}")
    simple = sum(1 for *_, hits in rows if len(hits) >= 1)
    multi = sum(1 for *_, hits in rows if len(hits) >= 2)
    print(f"  诊断合计: 词表命中 {simple}/{len(rows)}；命中≥2 个模式 {multi}")
    # 零代码白板（引擎 tag 通用路径即可玩）是行文字的确定性分类（zero_code_verdict）：
    # dump 未实现 + 零代码 → 也归「无需动」；其余 → 「未实现」（生成面）。
    verdicts = [(zero_code_verdict(text), cid, sc, text) for cid, _, sc, text, _ in rows]
    n_zero = sum(1 for v, *_ in verdicts if v == "zero-code")
    print(f"  最终判定（二值）: 无需动 {n_done + n_zero} 张（其中零代码白板 {n_zero} 张，行文字确定性分类）"
          f" / 未实现 {len(rows) - n_zero} 张（生成面）")
    for sc, n in Counter(sc for v, _, sc, _ in verdicts if v == "zero-code").most_common(10):
        print(f"    零代码 {n:4d}  {sc}")
    out0 = ROOT / "private" / "audit" / "zero-code-ok.tsv"
    out0.write_text("id\tset\ttext\ttext-class\tfinal\n" + "\n".join(
        f"{cid}\t{sc}\t{text}\t{v}\t{'no-action' if v == 'zero-code' else 'unimplemented'}"
        for v, cid, sc, text in verdicts) + "\n")
    out = ROOT / "private" / "audit" / "defshape-unimpl.tsv"
    out.parent.mkdir(parents=True, exist_ok=True)
    lines = ["id\tname\tset\ttext\tpatterns"] + [
        f"{cid}\t{name}\t{sc}\t{text}\t{'+'.join(hits)}"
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
    # 同一 ID 的上游 CardDef 和后续登记在同一文件，按整张卡计一次。
    seen = set()
    for folder in (LEAGUE, CARDSETS / "Legacy"):
        for path in sorted(folder.glob("*.cs")):
            code = path.read_text(encoding="utf-8-sig")
            if path.stem not in texts and not re.search(r'\[LeagueCard\(|cards\.Add\(|cards\["', code):
                continue
            if path.stem in seen:
                raise ValueError(f"duplicate card file: {path.stem}")
            seen.add(path.stem)
            defs.append(("League" if folder == LEAGUE else "CardsGen", path.stem, "",
                         str(path.relative_to(CARDSETS)), code))
    gen_files = sorted(CARDSETS.glob("*CardsGen.cs")) + sorted((CARDSETS / "Standard").glob("*CardsGen.cs"))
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
