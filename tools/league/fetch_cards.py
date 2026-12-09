"""下载或刷新 HearthstoneJSON 卡表(精简版) —— 卡牌定义、卡组代码解码、对手池都读这两份表。

用法: python tools/league/fetch_cards.py [--only zh|en] [--out DIR]

内容与现有文件相同不写盘; 不同才原子替换。刷新后重新生成卡牌定义: python tools/gen_league_facts.py
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

from league.cards import URL, URL_EN, check_and_update  # noqa: E402

TABLES = {"zh": (URL, ROOT / "facts" / "league" / "source" / "cards.zh.json"),
          "en": (URL_EN, ROOT / "facts" / "league" / "source" / "cards.en.json")}


def main() -> int:
    ap = argparse.ArgumentParser(description="下载或刷新卡表(全量 + 精简)")
    ap.add_argument("--only", choices=sorted(TABLES), help="只刷新一种语言(默认两种都刷新)")
    ap.add_argument("--out", type=Path, help="输出目录(默认 facts/league/source)")
    args = ap.parse_args()
    for name in sorted(TABLES):
        if args.only and args.only != name:
            continue
        url, path = TABLES[name]
        if args.out:
            path = args.out / path.name
        res = check_and_update(path, url=url)
        state = "已更新" if res["changed"] else "与现有内容一致, 未写盘"
        print(f"{path.name}: {res['new_count']} 张卡({state}) -> {path}")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
