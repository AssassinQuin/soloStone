"""按原型热度累加: 每个原型做到第几个版本时, 累计要补多少张卡、覆盖多少环境对局。

只规划有成型牌表的原型; 近似原型(status = approx, 卡池来自原型详情页)不进规划, 数量单独报出来。
环境总局数读 cardcov 写的 meta.tsv。缺卡清单是卡牌 ID。
"""
import sys

sys.stdout.reconfigure(encoding="utf-8")
BASE = sys.argv[1]

try:
    TOTAL = float(dict(l.rstrip("\n").split("\t") for l in open(f"{BASE}/meta.tsv", encoding="utf-8"))["total_games"])
except (OSError, KeyError, ValueError) as exc:
    raise SystemExit(f"读不到 {BASE}/meta.tsv 的 total_games, 先重新运行 cardcov: {exc}")

lines = [l.rstrip("\n").split("\t") for l in open(f"{BASE}/cards.tsv", encoding="utf-8")]
R = {r[1]: dict(zip(lines[0], r)) for r in lines[1:]}
D = [l.rstrip("\n").split("\t") for l in open(f"{BASE}/decks.tsv", encoding="utf-8")]

unknown = sorted({d[0] for d in D} - {"playable", "blocked", "approx"})
if unknown:
    raise SystemExit(f"decks.tsv 里有不认识的牌表状态: {unknown}")


def missing(d):
    miss = {x for x in d[6].split("|") if x}
    lost = sorted(miss - set(R))
    if lost:
        raise SystemExit(f"{d[1]} / {d[4]} 的缺卡不在 cards.tsv 里: {lost}")
    return miss


arch: dict[str, list[list[str]]] = {}
approx = []
for d in D:                                    # status arch games share version miss_n miss_ids
    if d[0] == "approx":
        approx.append(d[1])
    else:
        arch.setdefault(d[1], []).append(d)
if approx:
    print(f"approx (no deck lists, not planned): {len(approx)}  {' '.join(approx)}")

order = sorted(arch.items(), key=lambda kv: -float(kv[1][0][3]))


def run(label, max_versions, cover):
    done: set[str] = set()
    cum = 0
    cov = 0.0
    print(f"--- {label} ---")
    for name, vs in order:
        vs = sorted(vs, key=lambda d: -int(d[2]))
        a_games = float(vs[0][3]) * TOTAL
        got, used, batch = 0, 0, set()
        for d in vs[:max_versions]:
            ids = missing(d) - done
            if used >= 1 and got / a_games >= cover:
                break
            done |= ids
            batch |= ids
            got += int(d[2])
            used += 1
        cum += len(batch)
        cov += got
        print(f"  {name:26s} arch_games={a_games:6.0f} versions={used:2d} listed_cov={got / a_games * 100:5.1f}% "
              f"new_cards={len(batch):3d} cumulative_cards={cum:4d} meta_covered={cov / TOTAL * 100:5.1f}%")
    print()


listed_n = sum(len(vs) for vs in arch.values())
run("A: primary version of every archetype", 1, 9.0)
run("B: up to 3 versions per archetype", 3, 9.0)
run(f"C: all {listed_n} listed versions", 99, 9.0)
