"""刷新卡表的旧入口。现在一律走 tools/league/carddb.py update: 它会记下这次更新的差量、重新生成卡牌定义、列出要复核的卡。

用法: python tools/league/fetch_cards.py

内容与现有文件相同不写盘; 不同才原子替换。卡牌定义、卡组代码解码、对手池都读 facts/league/source/ 里的这两份表。
"""
from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

from league import carddb  # noqa: E402


def main() -> int:
    return carddb.cmd_update(ROOT)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
