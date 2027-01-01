"""两轮重演对账的逐局对比：用法 `python -I -B tools/league/roundcmp.py <新轮.json> [旧轮.json]`。

旧轮不给就自动挑 checks/ 目录里时间上最近的其它一轮。输出：总数、全对局数、
改善/回退清单、焦点局（C 类两局与三处回退的四局）的收敛数。
"""
import glob, json, os, sys
from pathlib import Path

def _focus():
    """焦点局清单：logging.conf 的 SOLOSTONE_ROUND_FOCUS（不硬编码；解析不了就空）。"""
    here = Path(__file__).resolve().parent
    try:
        for line in (here / "logging.conf").read_text(encoding="utf-8").splitlines():
            if line.startswith("SOLOSTONE_ROUND_FOCUS="):
                return [x.strip() for x in line.split("=", 1)[1].split(",") if x.strip()]
    except OSError:
        pass
    return []


def load(p):
    d = json.load(open(p, encoding='utf-8'))
    return {r['file'].replace('game-2026_12_', '').replace('.json', ''): r for r in d['records']}


def places(r):
    return len(r.get('mismatches', []))


def main(argv):
    new_path = argv[1]
    new = load(new_path)
    if len(argv) > 2:
        old_path = argv[2]
    else:
        here = os.path.dirname(os.path.abspath(new_path))
        others = sorted((p for p in glob.glob(os.path.join(here, 'replay-*.json')) if p != os.path.abspath(new_path)),
                        key=os.path.getmtime)
        if not others:
            print('no previous round file found next to the new one')
            return 1
        old_path = others[-1]
    old = load(old_path)
    print(f'compared against {os.path.basename(old_path)}')

    tot_old = sum(places(r) for r in old.values())
    tot_new = sum(places(r) for r in new.values())
    mo = {n for n, r in old.items() if r.get('fullyMatched')}
    mn = {n for n, r in new.items() if r.get('fullyMatched')}
    ex_new = sum(len(r.get('exempted') or []) for r in new.values())
    ex_old = sum(len(r.get('exempted') or []) for r in old.values())
    print(f'total places: {tot_old} -> {tot_new}  (exempted: {ex_old} -> {ex_new})')
    print(f'fully matched: {len(mo)} -> {len(mn)}  (new: {sorted(mn - mo)}, lost: {sorted(mo - mn)})')

    regressed, improved = [], []
    for n, r in new.items():
        a, b = places(old.get(n, {'mismatches': []})), places(r)
        if b > a:
            regressed.append((b - a, n, a, b))
        elif b < a:
            improved.append((a - b, n, a, b))
    print('improved:')
    for d, n, a, b in sorted(improved, reverse=True):
        print(f'  {n}: {a} -> {b} ({-d})')
    print('regressed:')
    for d, n, a, b in sorted(regressed, reverse=True):
        print(f'  {n}: {a} -> {b} (+{d})')

    focus=_focus()
    print('focus games:' + ('' if focus else ' (none configured)'))
    for n in focus:
        r = new.get(n)
        if r is None:
            print(f'  {n}: absent from the new round')
            continue
        a = places(old[n]) if n in old else '?'
        print(f'  {n}: {a} -> {places(r)}  matched={r.get("fullyMatched")}')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
