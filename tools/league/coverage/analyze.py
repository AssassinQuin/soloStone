"""读 cardcov 的 cards.tsv / decks.tsv, 汇总补卡缺口(按扩展包 / 原型 / 主流版本)。

卡牌一律按卡牌 ID: decks.tsv 的缺卡清单是卡牌 ID, 中文名只用来显示。
没有成型牌表的原型(status = approx, 卡池来自原型详情页)不进主版本统计, 单列一节。
"""
import sys
from collections import Counter, defaultdict

sys.stdout.reconfigure(encoding="utf-8")
BASE = sys.argv[1]

# cards.tsv 有表头; decks.tsv 没有(列: status arch games share version miss_n miss_ids)
lines = [l.rstrip("\n").split("\t") for l in open(f"{BASE}/cards.tsv", encoding="utf-8")]
R = [dict(zip(lines[0], r)) for r in lines[1:]]
D = [l.rstrip("\n").split("\t") for l in open(f"{BASE}/decks.tsv", encoding="utf-8")]

unknown = sorted({d[0] for d in D} - {"playable", "blocked", "approx"})
if unknown:
    raise SystemExit(f"decks.tsv 里有不认识的牌表状态: {unknown}")

out = []
p = out.append


def ids(row):
    return [x for x in row[6].split("|") if x]


p("== totals ==")
deck = [r for r in R if r["decklist"] == "1"]
c = Counter(r["status"] for r in deck)
p(f"cards={len(R)} decklist={len(deck)} impl={c['impl']} unimpl={c['unimpl']} absent={c['absent']} "
  f"idmismatch={c['id-mismatch']}")
st = Counter(d[0] for d in D)
p(f"decks={len(D)} playable={st['playable']} blocked={st['blocked']} approx={st['approx']}")
p("")

p("== status by set (cards in deck lists) ==")
by_set = defaultdict(Counter)
for r in R:
    by_set[r["set"]][r["status"]] += 1
for s, c in sorted(by_set.items(), key=lambda x: -(x[1]["absent"] + x[1]["unimpl"])):
    p(f"{s:26s} total={sum(c.values()):3d} impl={c['impl']:3d} unimpl={c['unimpl']:3d} absent={c['absent']:3d}")

p("")
p("== unimpl (facts in registry, no behaviour) ==")
for r in R:
    if r["status"] == "unimpl":
        p(f"  {r['id']:22s} {r['zh']:16s} {r['set']:14s} {r['type']:8s} games={r['games']} arch={r['arch_n']} note={r['note']}")

p("")
p("== impl without Power ==")
for r in R:
    if r["status"] == "impl" and r["power"] == "0":
        p(f"  {r['id']:22s} {r['zh']:16s} {r['type']:8s} {r['name']}")

by_id = {r["id"]: r for r in R}
listed = defaultdict(list)      # 成型牌表, 按原型
approx = {}                     # 近似原型
for d in D:
    if d[0] == "approx":
        approx[d[1]] = d
    else:
        listed[d[1]].append(d)
for vs in listed.values():
    # 第一行 = 该原型对局数最多的默认榜版本(cardcov 按榜单、对局数排好)
    vs.sort(key=lambda d: -int(d[2]))

p("")
p("== primary-version missing per archetype ==")
tot, union = 0, {}
for arch in sorted(listed, key=lambda a: -float(listed[a][0][3])):
    d = listed[arch][0]
    miss = ids(d)
    tot += len(miss)
    for cid in miss:
        if cid in by_id:
            union[cid] = by_id[cid]
        else:
            raise SystemExit(f"{arch} 的缺卡 {cid} 不在 cards.tsv 里")
    p(f"  {arch:26s} share={float(d[3]) * 100:5.1f}% primary='{d[4]}' missing={len(miss):2d}  {d[6]}")
p(f"  sum of primary missing = {tot}")

p("")
p("== union of missing across ALL primary versions, by set ==")
p(f"  distinct = {len(union)}")
for s, n in Counter(r["set"] for r in union.values()).most_common():
    p(f"    {s:26s} {n}")

p("")
p("== approximate archetypes (card pool from the archetype page, no deck list) ==")
ap_union = set()
for arch in sorted(approx, key=lambda a: -float(approx[a][3])):
    d = approx[arch]
    miss = ids(d)
    ap_union.update(miss)
    p(f"  {arch:26s} share={float(d[3]) * 100:5.1f}% approx missing={len(miss)}  {d[6]}")
p(f"  approximate distinct = {len(ap_union)}")

p("")
p("== all missing (unimpl+absent) by set ==")
allm = [r for r in R if r["status"] != "impl"]
for s, n in Counter(r["set"] for r in allm).most_common():
    p(f"    {s:26s} {n}")

p("")
p("== missing cards sorted by weighted games ==")
for r in sorted(allm, key=lambda r: -int(r["games"])):
    p(f"  {r['status']:6s} {r['id']:24s} {r['zh']:18s} {r['set']:22s} {r['type']:8s} games={r['games']:>7s} arch={r['arch_n']} copies={r['copies']}")

open(f"{BASE}/report.txt", "w", encoding="utf-8").write("\n".join(out))
print("ok", len(R), "missing", len(allm), "primary-union", len(union), "approx-union", len(ap_union))
