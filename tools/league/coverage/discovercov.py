"""发现池覆盖率测量（tracker 队列③ P3）：引擎真实发现池里已实现卡的占比，按职业/费用/扩展包切面。纯测量，不进引擎。

口径（判定二值）：
- 「已实现」唯一权威是引擎运行时 dump `private/audit/implemented-dump.tsv`（ImplementedDumpProof 落盘，
  implemented 列二值 1/0）；dump 缺失、表头不对或非二值就响亮退出并给重建命令（与 defshape.py 同一口径）。
- 发现池全量（eligible universe）＝零售卡表 facts/league/source/cards.en.json 里
  collectible==true、type ∈ {MINION,SPELL,WEAPON,LOCATION}、非 QUEST、非 TITAN、非 STARSHIP、
  非 TOY_330 —— 这是 LeaguePools.Extras 过滤条件（Collectible、Implemented、非 HERO、非 QUEST、
  非 NeverGenerated）去掉 Implemented 后的 Python 镜像；引擎运行时真实池＝其中 implemented==1
  的子集，所以「已实现占比」＝池张数 / eligible 张数。dbfId 去重（同一张卡的两个版本算一张，#225）。
- 切面：class/cost 取零售卡表的 cardClass/cost；set 优先引擎 dump 的 set 列（数字 id 经
  facts/league/sets.json 映射成代号），无 dump 行时退回零售 set。两套 set 代号不完全同名，引擎侧优先。
- 零售表不当 eligible 的引擎行（TB 牌、自制 token）不进切面，只在摘要报张数，留引擎侧核对。

用法: python -I -B tools/league/coverage/discovercov.py [--dump P] [--cards P] [--sets P] [--out P] [--detail P]
（--out 写切面 TSV；--detail 写逐卡明细，进池修复批直接可用。SOLOSTONE_IMPLEMENTED_DUMP 重定向 dump 路径，与 analyze.py 一致。）
"""
import argparse
import json
import os
import sys
from collections import Counter, defaultdict
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8")
ROOT = Path(__file__).resolve().parents[3]
DUMP = ROOT / "private" / "audit" / "implemented-dump.tsv"
CARDS = ROOT / "facts" / "league" / "source" / "cards.en.json"
SETS = ROOT / "facts" / "league" / "sets.json"
_DUMP_REBUILD = (
    "COPYFILE_DISABLE=1 bash tools/league/container.sh "
    "'SOLOSTONE_DUMP_IMPLEMENTED=private/audit/implemented-dump.tsv "
    "dotnet run -c Release --project tests/league/LeagueProof.csproj -- --implemented-dump-only'"
)
DUMP_HEADER = ["id", "implemented", "set", "type", "collectible"]
PLAYABLE_TYPES = {"MINION", "SPELL", "WEAPON", "LOCATION"}   # LeaguePools 只排除 HERO
NEVER_GEN_ZILLIAX = "TOY_330"  # DeckbuildingRules.Zilliax（豪华版 3000 本体）


def load_dump(path):
    """读实现集权威 dump：id → {impl, set, type, collectible}。表头和二值都严格检查（R12）。"""
    if not path.exists():
        raise SystemExit(
            f"implemented-dump.tsv 不存在（{path}）：实现状态只认引擎权威 dump。\n容器里重建：\n  {_DUMP_REBUILD}")
    rows = {}
    lines = path.read_text(encoding="utf-8").splitlines()
    if not lines or lines[0].split("\t") != DUMP_HEADER:
        raise SystemExit(f"{path} 表头不是 {'/'.join(DUMP_HEADER)}：请重新 dump。\n  {_DUMP_REBUILD}")
    for line in lines[1:]:
        if not line:
            continue
        row = line.split("\t")
        if len(row) < len(DUMP_HEADER) or row[0] in rows:
            raise SystemExit(f"{path} 有残行或重复 id（{row[:1]}）：请重新 dump。\n  {_DUMP_REBUILD}")
        if row[1] not in ("0", "1"):
            raise SystemExit(f"{path} 的 implemented 列不是二值（{row[0]}={row[1]!r}）：请重新 dump。\n  {_DUMP_REBUILD}")
        rows[row[0]] = {"impl": row[1] == "1", "set": row[2], "type": row[3], "collectible": row[4] == "1"}
    return rows


def wild_set_codes(sets_path):
    """sets.json → {数字 CardSet id: 代号}。core 是单独一项，years 里每年一组。"""
    cfg = json.loads(sets_path.read_text(encoding="utf-8"))
    codes = {}
    for entry in cfg.get("years", []):
        for s in entry.get("sets", []):
            codes[str(s["id"])] = s["code"]
    core = cfg.get("core") or {}
    if core.get("id") is not None:
        codes[str(core["id"])] = core["code"]
    return codes


def never_generated(card):
    """DeckbuildingRules.NeverGenerated 的 Python 镜像：Zilliax 3000 本体、Titan、星舰。返回原因，None=进池。"""
    mech = card.get("mechanics") or []
    if card["id"] == NEVER_GEN_ZILLIAX:
        return "zilliax3000"
    if "TITAN" in mech:
        return "titan"
    if "STARSHIP" in mech or "STARSHIP_PIECE" in mech:
        return "starship"
    return None


def load_universe(cards_path):
    """发现池全量：零售卡表过滤出可进发现池的行（不含实现判定）。
    返回 (id → 行, 排除计数, 零售表全部 id)——全部 id 给「引擎独有行」的对照用。"""
    recs = json.loads(cards_path.read_text(encoding="utf-8"))
    if isinstance(recs, dict):
        recs = recs.get("cards", [])
    universe = {}
    all_ids = set()
    dbfs = set()
    excluded = Counter()
    for r in recs:
        all_ids.add(r["id"])
        if not r.get("collectible"):
            continue
        if r.get("type") not in PLAYABLE_TYPES:
            excluded[f"type-{r.get('type')}"] += 1
            continue
        if "QUEST" in (r.get("mechanics") or []):
            excluded["quest"] += 1
            continue
        why = never_generated(r)
        if why:
            excluded[why] += 1
            continue
        # 同一张卡的两个版本算一张（#225）：dbfId 撞车时保留先到的一行。
        dbf = r.get("dbfId")
        if dbf is not None:
            if dbf in dbfs:
                excluded["dbf-dup"] += 1
                continue
            dbfs.add(dbf)
        universe[r["id"]] = {"name": r.get("name") or "", "class": r.get("cardClass") or "UNKNOWN",
                             "cost": r.get("cost"), "set": r.get("set") or "UNKNOWN"}
    return universe, excluded, all_ids


def cost_cell(cost):
    """费用切面的格子：0-9 原值，10 起并一档，缺费用 unknown。"""
    return "unknown" if cost is None else (str(cost) if cost < 10 else "10+")


def aggregate(universe, dump, set_codes):
    """按 class/cost/set 三个切面聚合。返回 (总体, {切面名: {值: 计数}}, 逐卡明细)。"""
    overall = {"pool": 0, "impl": 0, "unimpl_in_registry": 0, "absent": 0}
    facets = {dim: defaultdict(lambda: {"pool": 0, "impl": 0}) for dim in ("class", "cost", "set")}
    detail = []
    for cid, u in universe.items():
        in_dump = cid in dump
        impl = dump[cid]["impl"] if in_dump else False
        engine_set = dump[cid]["set"] if in_dump else u["set"]
        if engine_set.isdigit():
            engine_set = set_codes.get(engine_set, engine_set)
        cell = cost_cell(u["cost"])
        status = "absent" if not in_dump else ("impl" if impl else "unimpl")
        overall["pool"] += 1
        overall["unimpl_in_registry" if status == "unimpl" else status] += 1
        for dim, value in (("class", u["class"]), ("cost", cell), ("set", engine_set)):
            facets[dim][value]["pool"] += 1
            facets[dim][value]["impl"] += impl
        detail.append({"id": cid, "name": u["name"], "class": u["class"], "cost": u["cost"],
                       "set": engine_set, "status": status})
    return overall, facets, detail


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dump", default=str(os.environ.get("SOLOSTONE_IMPLEMENTED_DUMP") or DUMP))
    ap.add_argument("--cards", default=str(CARDS))
    ap.add_argument("--sets", default=str(SETS))
    ap.add_argument("--out", help="切面 TSV 输出路径")
    ap.add_argument("--detail", help="逐卡明细 TSV 输出路径（进池修复批的料单）")
    args = ap.parse_args()

    dump = load_dump(Path(args.dump))
    universe, excluded, retail_ids = load_universe(Path(args.cards))
    set_codes = wild_set_codes(Path(args.sets))
    # 引擎表里有、零售表整张没有的（TB 牌、自制 token）：只报张数，不进切面。
    # 对照全部零售 id（不是 universe）：NeverGenerated 排除掉的卡零售表里有，不算引擎独有。
    engine_only_eligible = [cid for cid in set(dump) - retail_ids
                            if dump[cid]["impl"] and dump[cid]["collectible"] and dump[cid]["type"] in PLAYABLE_TYPES]

    overall, facets, detail = aggregate(universe, dump, set_codes)
    lines = []
    p = lines.append
    share = overall["impl"] / overall["pool"] * 100 if overall["pool"] else 0.0
    p(f"universe={overall['pool']} implemented={overall['impl']} ({share:.1f}%) "
      f"unimpl_in_registry={overall['unimpl_in_registry']} absent_from_registry={overall['absent']}")
    p("excluded_from_universe: " + "  ".join(f"{k}={v}" for k, v in sorted(excluded.items())))
    p(f"engine_only_eligible={len(engine_only_eligible)}")
    for dim in ("class", "cost", "set"):
        if dim == "cost":
            rows = sorted(facets[dim].items(), key=lambda kv: (kv[0] == "unknown" or kv[0] == "10+",
                                                               int(kv[0]) if kv[0].isdigit() else 0))
        else:
            rows = sorted(facets[dim].items(), key=lambda kv: (-kv[1]["pool"], kv[0]))
        p(f"== by {dim} ==")
        for value, c in rows:
            sh = c["impl"] / c["pool"] * 100 if c["pool"] else 0.0
            p(f"  {value:24s} pool={c['pool']:4d} impl={c['impl']:4d} share={sh:5.1f}%")
    print("\n".join(lines))

    if args.out:
        out = Path(args.out)
        out.parent.mkdir(parents=True, exist_ok=True)
        with open(out, "w", encoding="utf-8") as fh:
            fh.write("dim\tvalue\tpool\timplemented\tshare\n")
            for dim in ("class", "cost", "set"):
                for value, c in facets[dim].items():
                    sh = c["impl"] / c["pool"] * 100 if c["pool"] else 0.0
                    fh.write(f"{dim}\t{value}\t{c['pool']}\t{c['impl']}\t{sh:.1f}\n")
    if args.detail:
        out = Path(args.detail)
        out.parent.mkdir(parents=True, exist_ok=True)
        with open(out, "w", encoding="utf-8") as fh:
            fh.write("id\tname\tclass\tcost\tset\tstatus\n")
            for d in sorted(detail, key=lambda x: (x["status"], x["id"])):
                fh.write(f"{d['id']}\t{d['name']}\t{d['class']}\t{'' if d['cost'] is None else d['cost']}\t"
                         f"{d['set']}\t{d['status']}\n")


if __name__ == "__main__":
    main()
