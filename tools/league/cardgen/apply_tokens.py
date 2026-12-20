"""衍生行应用器（负责人 2026-12-20：机械段脚本化）。

卡代理按约定把需要的 tokens.txt 行写进结构化报告（JSON 数组：{"id","dbf","note"}），
本脚本把它们追加进 facts/league/tokens.txt（带日期注释），随后由 gen_league_facts.py 重生成。
用法: python -I -B tools/league/cardgen/apply_tokens.py <报告.json> [报告2.json ...]
      python -I -B tools/league/cardgen/apply_tokens.py --stdin   # 从管道读同样的 JSON
幂等：已在 tokens.txt 里的 id 跳过。
"""
from __future__ import annotations

import json
import sys
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
TOKENS = ROOT / "facts" / "league" / "tokens.txt"


def main(argv):
    if not argv:
        print(__doc__)
        return 2
    rows: list[dict] = []
    if argv[0] == "--stdin":
        rows = json.loads(sys.stdin.read())
    else:
        for p in argv:
            rows.extend(json.loads(Path(p).read_text(encoding="utf-8")))
    existing = {line.strip() for line in TOKENS.read_text(encoding="utf-8").splitlines() if line.strip()}
    stamp = datetime.now(timezone.utc).strftime("%Y-%m-%d")
    added = []
    with TOKENS.open("a", encoding="utf-8", newline="\n") as handle:
        for row in rows:
            cid = str(row["id"]).strip()
            if cid in existing:
                continue
            note = (row.get("note") or "").strip()
            line = f"{cid}    # {stamp} 卡代理挂账：{note}" if note else cid
            handle.write(line + "\n")
            existing.add(cid)
            added.append(f"{cid} (dbf {row.get('dbf', '?')})")
    print(f"added {len(added)} row(s): {', '.join(added) if added else '(none — all already present)'}")
    print("next: python -I -B tools/gen_league_facts.py")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
