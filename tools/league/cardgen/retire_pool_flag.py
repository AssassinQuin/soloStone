#!/usr/bin/env python
"""退役卡文件里的 ExcludeFromLegacyRandomPools = true 内联写法（负责人 2026-12-20：「不用 true false 这种」，
卡的归属按版本派生——facts/league/sets.json + Loader/StandardSets.cs；老式池的口径在 Cards.InLegacyRandomPools）。

只删 `card.ExcludeFromLegacyRandomPools = true;` 这个 token（含无空格写法），删后收掉行内双空格、
丢掉因此变空的行。读法（!card.ExcludeFromLegacyRandomPools）、tag 2936/4445 推导、引擎读点都不在范围。
幂等：改动为零时如实报告。合并批次后对新进卡文件重跑一遍即可（2026-12-20 约定）。

用法: python -I -B tools/league/retire_pool_flag.py [仓库根，默认 git top-level]
"""
from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path

TOKEN = re.compile(r"card\.ExcludeFromLegacyRandomPools\s*=\s*true;")


def main() -> int:
    root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(
        subprocess.run(["git", "rev-parse", "--show-toplevel"], capture_output=True, text=True, check=True).stdout.strip()
    )
    targets = sorted((root / "engine" / "SabberStoneCore" / "src" / "CardSets").rglob("*.cs"))
    files = 0
    tokens = 0
    for path in targets:
        lines = path.read_text(encoding="utf-8").splitlines()
        out = []
        changed = 0
        for line in lines:
            new = TOKEN.sub("", line)
            if new != line:
                changed += 1
                new = re.sub(r" {2,}", " ", new).rstrip()
            if new.strip() == "" and line.strip() != "":
                continue  # 删空了的行直接丢掉
            out.append(new)
        if changed:
            path.write_text("\n".join(out) + "\n", encoding="utf-8")
            files += 1
            tokens += changed
    print(f"retire_pool_flag: {tokens} tokens removed from {files} files"
          if tokens else "retire_pool_flag: nothing to remove (already retired)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
