"""按原型热度累加: 每个原型做到第几个版本时, 累计要补多少张卡、覆盖多少环境对局。"""
import sys

sys.stdout.reconfigure(encoding="utf-8")
BASE = sys.argv[1]
TOTAL = 314892.0

lines = [l.rstrip("\n").split("\t") for l in open(f"{BASE}/cards.tsv", encoding="utf-8")]
R = {r[1]: dict(zip(lines[0], r)) for r in lines[1:]}
D = [l.rstrip("\n").split("\t") for l in open(f"{BASE}/decks.tsv", encoding="utf-8")]

arch: dict[str, list[list[str]]] = {}
for d in D:                                    # status arch games share version miss_n miss_names
    arch.setdefault(d[1], []).append(d)
zh2id = {}
for r in R.values():
    zh2id.setdefault(r["zh"], r["id"])


def missing(d):
    return {zh2id[n] for n in d[6].split("|") if n in zh2id}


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


run("A: primary version of every archetype", 1, 9.0)
run("B: up to 3 versions per archetype", 3, 9.0)
run("C: all 244 versions", 99, 9.0)
