"""读 cardcov 的 cards.tsv / decks.tsv, 汇总补卡缺口(按扩展包 / 原型 / 主流版本)。"""
import sys
from collections import Counter, defaultdict

sys.stdout.reconfigure(encoding="utf-8")
BASE = sys.argv[1]

# cards.tsv 有表头; decks.tsv 没有(列: status arch games share version miss_n miss_names)
lines = [l.rstrip("\n").split("\t") for l in open(f"{BASE}/cards.tsv", encoding="utf-8")]
R = [dict(zip(lines[0], r)) for r in lines[1:]]
D = [l.rstrip("\n").split("\t") for l in open(f"{BASE}/decks.tsv", encoding="utf-8")]

out = []
p = out.append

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

prim = {}
for d in D:
    prim.setdefault(d[1], d)          # 第一行 = 该原型对局数最多的默认榜版本

p("")
p("== primary-version missing per archetype ==")
byzh = {}
for r in R:
    byzh.setdefault(r["zh"], r)
tot, union = 0, {}
for arch, d in prim.items():
    names = [x for x in d[6].split("|") if x]
    tot += len(names)
    for zh in names:
        if zh in byzh:
            union[byzh[zh]["id"]] = byzh[zh]
    p(f"  {arch:26s} share={float(d[3]) * 100:5.1f}% primary='{d[4]}' missing={len(names):2d}  {d[6]}")
p(f"  sum of primary missing = {tot}")

p("")
p("== union of missing across ALL primary versions, by set ==")
p(f"  distinct = {len(union)}")
for s, n in Counter(r["set"] for r in union.values()).most_common():
    p(f"    {s:26s} {n}")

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
print("ok", len(R), "missing", len(allm), "primary-union", len(union))
