"""抓取 HSMonk 狂野环境 -> 对手池 JSON —— 核心逻辑在 tools/league/metapool.py。

用法: python tools/league/fetch_pool.py [--out data/league/wild-meta-<YYYY-MM>.json] [--per-class 3]
                                          [--pages 5] [--cache-dir DIR]
       python tools/league/fetch_pool.py --apply-owner-only [--out ...]      不重抓, 只并负责人牌表
       python tools/league/fetch_pool.py --apply-archive private/hsmonk     不重抓, 从存档扩池

退出码: 0 成功; 1 抓到了但有 dbfId 映射不到卡表(先跑 carddb.py update 刷新卡表);
2 卡表缺失或抓取失败(不落盘)。--cache-dir 把抓到的页面存盘复用, 只在调试解析逻辑时用
(缓存会过期, 正式重建不要带)。
"""
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

from league import metapool  # noqa: E402
from league.cards import CardDB  # noqa: E402


def _print_archive_report(report: dict) -> None:
    """存档扩池的报告: 收了谁、剔了哪些牌表(缺卡清单)、跳过名单与缘由。"""
    print(f"── 存档扩池 · {report['archive']} · {report['pages']} 页 ──")
    for a in report["added"]:
        print(f"  + {a['card_class']:<13} {a['name']:<28} {a['games']:>6} 局, "
              f"成型牌表 {a['versions']} 套(闸剔 {a['dropped']})")
    for d in report["dropped"]:
        print(f"  - 剔除 {d['name']} ({d['deck_id']}): 缺 {len(d['missing'])} 张: {', '.join(d['missing'][:12])}"
              + (" …" if len(d["missing"]) > 12 else ""))
    for s in report["skipped"]:
        print(f"  · 跳过 {s['slug']}: {s['reason']}"
              + (f"({s['games']} 局)" if s.get("games") else ""))


def main() -> int:
    ap = argparse.ArgumentParser(description="抓取 HSMonk 狂野环境 -> 对手池 JSON")
    ap.add_argument("--out", default=None, help="输出路径(默认 data/league/wild-meta-<YYYY-MM>.json)")
    ap.add_argument("--per-class", type=int, default=3, help="每个职业取对局数最多的几个原型(默认 3)")
    ap.add_argument("--pages", type=int, default=metapool.PAGES, help="牌表库每档筛选取几页(匿名上限 5)")
    ap.add_argument("--cards", default=str(ROOT / "facts" / "league" / "source" / "cards.zh.json"), help="卡表路径")
    ap.add_argument("--owner-file", default=str(ROOT / "data" / "league" / "owner-lists.json"),
                    help="负责人牌表文件(构建收尾合并; --apply-owner-only 时不重抓)")
    ap.add_argument("--apply-owner-only", action="store_true",
                    help="不重抓 HSMonk: 把负责人牌表合并进 --out 指向的现成池文件")
    ap.add_argument("--apply-archive", default=None, metavar="DIR",
                    help="不重抓 HSMonk: 把 hsmonk 存档(DIR, private/hsmonk 的抓取落盘)里带成型牌表的"
                         "新原型并进 --out 指向的现成池文件, 可玩性闸按 --implemented-dump 把关")
    ap.add_argument("--implemented-dump", default=str(ROOT / "private" / "audit" / "implemented-dump.tsv"),
                    help="引擎实现 dump(可玩性闸的权威; ImplementedDumpProof 落盘)")
    ap.add_argument("--no-owner", action="store_true", help="这一次不合并负责人牌表")
    ap.add_argument("--cache-dir", default=None, help="页面缓存目录(仅调试解析用; 缓存会过期, 正式重建不要带)")
    args = ap.parse_args()

    carddb = CardDB(args.cards)
    if not len(carddb):
        print(f"卡表不存在或为空: {args.cards} —— 先跑 python tools/league/carddb.py update", file=sys.stderr)
        return 2
    owner = metapool.load_owner_lists(args.owner_file) if not args.no_owner else None

    if args.apply_archive:
        archive = Path(args.apply_archive)
        pool_path = Path(args.out) if args.out else sorted(
            (ROOT / "data" / "league").glob("wild-meta-*.json"), key=lambda p: p.stat().st_mtime)[-1]
        pool = json.loads(pool_path.read_text(encoding="utf-8"))
        report = metapool.expand_from_archive(pool, archive, carddb, args.implemented_dump)
        metapool.write_pool(pool, pool_path)
        _print_archive_report(report)
        metapool.print_summary(pool)
        print(f"存档扩池已写入 {pool_path}: +{len(report['added'])} 个原型")
        return 1 if pool["unmapped"] else 0

    if args.apply_owner_only:
        pool_path = Path(args.out) if args.out else sorted(
            (ROOT / "data" / "league").glob("wild-meta-*.json"), key=lambda p: p.stat().st_mtime)[-1]
        pool = json.loads(pool_path.read_text(encoding="utf-8"))
        metapool.apply_owner_lists(pool, owner or {"deleted_slugs": [], "archetypes": [], "versions": []}, carddb)
        metapool.write_pool(pool, pool_path)
        metapool.print_summary(pool)
        print(f"负责人牌表已合并进 {pool_path}")
        return 1 if pool["unmapped"] else 0

    pool = metapool.build_pool(carddb, per_class=args.per_class, pages=args.pages,
                               http_get=metapool.cached_get(args.cache_dir) if args.cache_dir
                               else metapool.http_get,
                               owner=owner)
    out = Path(args.out) if args.out else ROOT / "data" / "league" / f"wild-meta-{pool['fetched_at'][:7]}.json"
    metapool.write_pool(pool, out)
    metapool.print_summary(pool)
    print(f"已写入 {out} ({out.stat().st_size // 1024} KB)")
    return 1 if pool["unmapped"] else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
