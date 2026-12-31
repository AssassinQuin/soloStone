# r8-judge 判读脚本：firsttest-r8 两臂配对分歧 + McNemar 精确检验
# 口径照 fitagr-judge 先例（tracker 2.3 首测 A 条目）：220 配对局（含 OTK 探针），
# seat1=被测模型（bv1 臂=base-v1-r8 / r5 臂=round5 aligned），winner=1 即该臂模型胜。
# 配对键=seed+first（同种子同先手，两臂逐局同构）。
import csv, glob, math, os, sys
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))

def load(prefix):
    rows = {}
    for path in sorted(glob.glob(os.path.join(HERE, prefix + "-quick-*.tsv"))):
        with open(path, newline="", encoding="utf-8") as f:
            for r in csv.DictReader(f, delimiter="\t"):
                key = (int(r["seed"]), int(r["first"]), r["archetype2"])
                assert key not in rows, "dup key %s in %s" % (key, path)
                rows[key] = r
    return rows

bv1 = load("firsttest-bv1-r8")
r5 = load("firsttest-r5-r8")

assert set(bv1) == set(r5), "两臂 key 集不一致"

def won(r):  # seat1 = 模型
    return r["winner"] == "1"

def arm_stats(rows):
    total = len(rows)
    w = sum(1 for r in rows.values() if won(r))
    unfinished = [k for k, r in rows.items() if r["finished"] != "1"]
    tied = [k for k, r in rows.items() if r["tied"] == "1"]
    return total, w, unfinished, tied

tb, wb, ub, td_b = arm_stats(bv1)
tr, wr, ur, td_r = arm_stats(r5)

only_b = [k for k in bv1 if won(bv1[k]) and not won(r5[k])]
only_r = [k for k in bv1 if not won(bv1[k]) and won(r5[k])]
both_w = [k for k in bv1 if won(bv1[k]) and won(r5[k])]
both_l = [k for k in bv1 if not won(bv1[k]) and not won(r5[k])]

# McNemar 精确：b=only_b, c=only_r, p = 2*binom.cdf(min(b,c), b+c, 0.5)，cap 1
b, c = len(only_b), len(only_r)
n = b + c
m = min(b, c)
cdf = sum(math.comb(n, k) for k in range(0, m + 1)) / (2.0 ** n)
p = min(1.0, 2.0 * cdf)

# 探针（slice 10 的种子段）
probe_bv1 = [r for k, r in bv1.items() if k[0] >= 900000 or "OTK" in r["archetype2"] or "克苏恩" in r["archetype2"]]
print("== r8 首测配对核验（判读脚本直读 TSV，不手抄）==")
print("bv1 臂: %d 局 %d 胜 (%.1f%%)  未完 %d 平 %d" % (tb, wb, 100.0 * wb / tb, len(ub), len(td_b)))
print("r5  臂: %d 局 %d 胜 (%.1f%%)  未完 %d 平 %d" % (tr, wr, 100.0 * wr / tr, len(ur), len(td_r)))
print("Δpp = %+.1f" % (100.0 * (wb - wr) / tb))
print("配对（含探针 %d 局）: 双胜 %d / 双负 %d / bv1-only %d / r5-only %d" % (
    len(bv1), len(both_w), len(both_l), b, c))
print("McNemar 精确 p = %.4g" % p)
if ub: print("bv1 未完局:", ub)
if ur: print("r5 未完局:", ur)

# 分主赛/探针两段再各报一次（探针不进总账，单列核验）
def seg(keys, label):
    b_arm = sum(1 for k in keys if won(bv1[k]))
    r_arm = sum(1 for k in keys if won(r5[k]))
    ob = sum(1 for k in keys if won(bv1[k]) and not won(r5[k]))
    orr = sum(1 for k in keys if not won(bv1[k]) and won(r5[k]))
    nn = ob + orr
    mm = min(ob, orr)
    pp = min(1.0, 2.0 * sum(math.comb(nn, j) for j in range(0, mm + 1)) / (2.0 ** nn)) if nn else 1.0
    print("[%s] %d 局: bv1 %d (%.1f%%) vs r5 %d (%.1f%%) Δpp=%+.1f  分歧 %d/%d  p=%.4g" % (
        label, len(keys), b_arm, 100.0 * b_arm / len(keys), r_arm, 100.0 * r_arm / len(keys),
        100.0 * (b_arm - r_arm) / len(keys), ob, orr, pp))

main_keys = [k for k in bv1 if k not in set(k for k, r in bv1.items()
             if "OTK" in r["archetype2"] or "克苏恩" in r["archetype2"] or k[0] >= 900000)]
seg(main_keys, "主赛")
seg([k for k in bv1 if k not in main_keys], "探针")

# 逐对手计数对账（应与 result 文件表逐行一致）
per = defaultdict(lambda: [0, 0, 0])
for k, r in bv1.items():
    if k in main_keys or True:
        per[r["archetype2"]][0] += 1
        per[r["archetype2"]][1] += 1 if won(bv1[k]) else 0
        per[r["archetype2"]][2] += 1 if won(r5[k]) else 0
print("-- 逐对手（archetype2: 局数 bv1胜 r5胜）--")
for a in sorted(per):
    n_, b_, r_ = per[a]
    print("  %-24s %3d  %3d (%4.1f%%)  %3d (%4.1f%%)  Δpp=%+.1f" % (
        a, n_, b_, 100.0 * b_ / n_, r_, 100.0 * r_ / n_, 100.0 * (b_ - r_) / n_))
