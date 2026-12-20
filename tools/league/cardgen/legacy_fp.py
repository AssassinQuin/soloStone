"""旧式登记的指纹基线（负责人 2026-12-20：「存量卡牌清洗为最新版本——便宜的先做」）。

LeagueCards.cs 里 register() 登记的卡（2026-12-12 之前的旧式，无 [LeagueCard] 指纹钉），
把每张 id 在 facts/league/wild.json 里的 fp 存进 facts/league/legacy-fingerprints.json；
配套的 proof（tests/league/LegacyFingerprintsProof.cs）比对当前行——卡表一动、行没跟着
登记走就红（TID_714 那次 7/10 的教训）。全量转标准单卡文件是 C2 生成器的活，另批做。

用法:
  python -I -B tools/league/cardgen/legacy_fp.py            # 重算基线（差异打印出来）
  python -I -B tools/league/cardgen/legacy_fp.py --check    # 只比对不写（CI/proof 用）
"""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
LEAGUE_CARDS = ROOT / "engine" / "SabberStoneCore" / "src" / "CardSets" / "Client" / "Sets" / "League" / "LeagueCards.cs"
WILD = ROOT / "facts" / "league" / "wild.json"
BASELINE = ROOT / "facts" / "league" / "legacy-fingerprints.json"

REGISTER = re.compile(r'register\([^,]+,\s*"([A-Z0-9_]+)"')


def registered_ids() -> list[str]:
    text = LEAGUE_CARDS.read_text(encoding="utf-8")
    seen, ids = set(), []
    for match in REGISTER.finditer(text):
        cid = match.group(1)
        if cid not in seen:
            seen.add(cid)
            ids.append(cid)
    return ids


def main(argv):
    check_only = "--check" in argv
    rows = {r["id"]: r for r in json.loads(WILD.read_text(encoding="utf-8"))["overlay"]["cards"]}
    ids = registered_ids()
    current = {cid: rows[cid]["fp"] for cid in ids if cid in rows and rows[cid].get("fp")}
    baseline = json.loads(BASELINE.read_text(encoding="utf-8")) if BASELINE.exists() else {}

    added = sorted(set(current) - set(baseline))
    removed = sorted(set(baseline) - set(current))
    changed = sorted(cid for cid in set(current) & set(baseline) if current[cid] != baseline[cid])

    if check_only:
        if added or removed or changed:
            print(f"legacy fingerprints drifted: +{len(added)} -{len(removed)} ~{len(changed)}")
            if changed:
                for cid in changed:
                    print(f"  ~ {cid}: {baseline[cid]} -> {current[cid]}（卡表变了，登记的卡要复核行为）")
            if added:
                print(f"  + {', '.join(added)}（新行进基线：跑 cardgen/legacy_fp.py 重算）")
            if removed:
                print(f"  - {', '.join(removed)}（行没了）")
            return 1
        print(f"legacy fingerprints hold ({len(baseline)} ids)")
        return 0

    BASELINE.write_text(json.dumps(current, ensure_ascii=False, indent=1, sort_keys=True) + "\n",
                        encoding="utf-8", newline="\n")
    print(f"baseline written: {len(current)} ids (+{len(added)} new, -{len(removed)} gone, ~{len(changed)} changed)")
    for cid in changed:
        print(f"  ~ {cid}: {baseline.get(cid, '?')} -> {current[cid]}")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
