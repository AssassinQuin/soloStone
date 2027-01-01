"""核对 D1 草案。默认只读，--repair-out 另存按已知暴露合并家族的候选，不封存盲测。"""
from __future__ import annotations

import argparse
import hashlib
import json
import sys
from collections import Counter, defaultdict
from itertools import combinations
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import deck_partition as dp  # noqa: E402

# 固定历史证据，不跟随未来脚本默认值漂移。首轮 arena 实际清单未核实，保守排除默认五副。
DIAGNOSTICS = {
    "refactor_f1": ("db69f7397791", "048035783c61", "f83b7bd5a407", "48da38ea33ca",
                    "3f56c41beaa3", "926f2d2f6f02", "1e05d07767f5", "648eb9c45aac"),
    "arena_defaults": ("e79e47d1e5e0", "3541723a397a", "75cf19e10073", "87cdd0e7d08a", "cdfa4a877bff"),
    "tracker_round1_contrast": ("953d43b55ac7", "cc2300ba092d", "5721c31244db", "c25ba1e25eb2",
                                "48da38ea33ca", "c085813847da", "067cbecd0b99"),
    "tracker_renathal_smoke": ("7ab521fada72",),
    "tracker_exact_matchups": ("445bf35513db", "ce99334d07d1", "de1e639fb8ed", "f3a41b8edb59",
                               "7b094ef90c65", "7bac224aac47", "d43cc594e29d", "76a94c891d51",
                               "a90f56ec5a26", "46940e7a0879", "ea1af5292011", "c3b168896e50",
                               "a9a62d97d31a", "af0fca84f792", "e267910ad636", "0b8da07b2a4e",
                               "57f245524cd8", "e1e9d40e6cf5", "ea687d855b2c", "106834d67c14"),
}


def fact_rows() -> list[dict]:
    """读取引擎的基础卡表和联赛补充定义。"""
    rows = []
    for path in ("facts/violet-hold-2026-09.json", "facts/league/wild.json"):
        data = json.loads((dp.ROOT / path).read_text(encoding="utf-8"))
        rows.extend(data["cards"])
        rows.extend(data["overlay"]["cards"])
    return rows


def _identity_links(ids: set[str], rows: list[dict]) -> tuple[dict, list]:
    # CardIdentity.ComputeLinks 的保守子集。只用池内有直接 dbf 证据的身份关系，
    # 前缀和同名只提示候选，构筑身份相同也不保证实战行为可互换。
    cards = {row["id"]: row for row in rows if row["id"] in ids}
    if missing := ids - cards.keys():
        raise ValueError(f"卡表缺少 {sorted(missing)}")
    by_id = Counter(row["id"] for row in rows)
    by_dbf = Counter(row["dbf"] for row in rows)
    for cid, row in cards.items():
        if by_id[cid] != 1 or by_dbf[row["dbf"]] != 1:
            raise ValueError(f"卡表身份不唯一 {cid}")

    tags = {cid: dict(row["tags"]) for cid, row in cards.items()}
    dbfs = {row["dbf"]: cid for cid, row in cards.items()}
    names = defaultdict(list)
    candidates = set()
    links = {}
    for cid in sorted(ids):
        row, tag = cards[cid], tags[cid]
        if row.get("name") and tag.get(202):
            names[row["name"], tag[202]].append(cid)
        for prefix in dp.REPRINT_PREFIXES:
            if cid.startswith(prefix) and cid[len(prefix):] in ids:
                candidates.add(tuple(sorted((cid, cid[len(prefix):]))))

        # tag 858 也出现在与原卡无关的非收藏卡上。两端须可收集、同名、同类型，
        # 所有显式来源（1413、858、overlay）须一致。别名链留待核查。
        targets = {n for n in (tag.get(1413), tag.get(858), row.get("originalDbf")) if n}
        originals = {dbfs[n] for n in targets if n in dbfs}
        if row.get("originalId") in ids:
            originals.add(row["originalId"])
        for original in originals - {cid}:
            candidates.add(tuple(sorted((cid, original))))
            other = cards[original]
            if (targets == {other["dbf"]} and row.get("originalId", original) == original
                    and ("originalId" in row) == ("originalDbf" in row)
                    and tag.get(321) == tags[original].get(321) == 1
                    and row.get("name") and row["name"] == other.get("name")
                    and tag.get(202) and tag[202] == tags[original].get(202)):
                links[cid] = original
    for group in names.values():
        candidates.update(combinations(group, 2))
    unresolved = [[a, b] for a, b in sorted(candidates) if links.get(a) != b and links.get(b) != a]
    if set(links) & set(links.values()):
        raise ValueError("重印身份链须逐项核查")
    return links, unresolved


def _placements(decks: list[dp.Deck], doc: dict) -> dict[str, tuple[str, str]]:
    if doc["format"] != dp.FORMAT or doc["status"] != "draft":
        raise ValueError("只接受当前版本的分区草案")
    expected = {d.key: d for d in decks}
    seen = set()
    placed = {}
    for family in doc["families"]:
        name, split = family["family"], family["split"]
        if not name or name in seen or split not in dp.SPLITS or not family["members"]:
            raise ValueError(f"无效家族或分区 {name} {split}")
        seen.add(name)
        for member in family["members"]:
            key = member["deck"]
            if key in placed or key not in expected:
                raise ValueError(f"重复或未知牌表 {key}")
            deck = expected[key]
            if family["card_class"] != deck.card_class or sorted(member["cards"]) != [
                    [cid, n] for cid, n in sorted(deck.multiset.items())]:
                raise ValueError(f"牌表职业或主牌与来源不符 {key}")
            placed[key] = (name, split)
    if missing := expected.keys() - placed.keys():
        raise ValueError(f"分区缺牌表 {sorted(missing)}")
    return placed


def audit_partition(pool: dict, doc: dict, rows: list[dict], *, threshold: float = dp.DEFAULT_THRESHOLD) -> dict:
    """对既有分区逐对查找达到同职业单链接阈值、却分属不同家族或分区的牌表。"""
    if not 0 < threshold <= 1:
        raise ValueError("家族阈值须在 (0, 1] 内")
    decks, gaps = dp.collect_decks(pool)
    if not decks or any(g["kind"] == "duplicate_deck_key" for g in gaps):
        raise ValueError("完整牌表为空或键重复")
    placed = _placements(decks, doc)
    ids = {cid for deck in decks for cid in deck.multiset}
    links, unresolved = _identity_links(ids, rows)
    decks, _ = dp.collect_decks(pool, links)
    raw_cross_split, cross_family, cross_split = [], [], []
    for x, y in combinations(decks, 2):
        fx, sx = placed[x.key]
        fy, sy = placed[y.key]
        if fx == fy or x.card_class != y.card_class:
            continue
        edge = {"decks": [x.key, y.key], "families": [fx, fy], "splits": [sx, sy]}
        raw = dp.jaccard(x.multiset, y.multiset)
        similarity = dp.jaccard(x.canonical, y.canonical)
        if sx != sy and raw >= threshold:
            raw_cross_split.append(dict(edge, similarity=raw))
        if similarity >= threshold:
            cross_family.append(dict(edge, similarity=similarity))
            if sx != sy:
                cross_split.append(cross_family[-1])
    return {"ok": not (unresolved or cross_family or raw_cross_split), "status": doc["status"],
            "threshold": threshold, "decks": len(decks), "main_card_ids": len(ids),
            "families": len(doc["families"]), "canonical_families": len(dp.cluster(decks, threshold)),
            "reprints": links, "unresolved": unresolved, "raw_cross_split": raw_cross_split,
            "cross_split": cross_split, "cross_family": cross_family}


def _exposures(pool: dict, trained, diagnostic) -> dict:
    # Decks.cs 同时接受 deck_id 与代码指纹。暴露记录用任一种键都要命中同一副。
    aliases = defaultdict(set)
    for arch in pool["archetypes"]:
        for version in arch.get("versions") or []:
            key = dp.deck_key(version)
            aliases[key].add(key)
            if version.get("code"):
                aliases[dp.deck_key({"code": version["code"]})].add(key)

    def resolve(keys):
        result = set()
        for key in keys:
            if len(aliases.get(key, ())) != 1:
                raise ValueError(f"暴露记录牌表键未知或有歧义 {key}")
            result.update(aliases[key])
        return sorted(result)

    known = {origin: resolve(k for k in keys if k in aliases) for origin, keys in DIAGNOSTICS.items()}
    return {"trained": resolve(trained), "diagnostic": resolve(diagnostic), **known}


def repair_partition(pool: dict, doc: dict, rows: list[dict], *, threshold: float = dp.DEFAULT_THRESHOLD,
                     trained=(), diagnostic=()) -> dict:
    """保留既有分区约束。整族取暴露最深的用途，绝不重新抽取留出或凑比例。"""
    report = audit_partition(pool, doc, rows, threshold=threshold)
    if report["unresolved"]:
        raise ValueError(f"重印证据不足 {report['unresolved']}")
    links = report["reprints"]
    decks, gaps = dp.collect_decks(pool, links)
    placed = _placements(decks, doc)
    families = dp.cluster(decks, threshold)
    families.sort(key=lambda family: (family.card_class, family.name))
    exposures = _exposures(pool, trained, diagnostic)
    training = set(exposures["trained"])
    observed = {key for kind, keys in exposures.items() if kind != "trained" for key in keys}
    owners = {}
    changes = []
    for family in families:
        keys = {deck.key for deck in family.decks}
        prior = {placed[key] for key in keys}
        for name, _ in prior:
            if owners.setdefault(name, family.name) != family.name:
                raise ValueError(f"当前阈值会拆分原家族 {name}")
        splits = {split for _, split in prior}
        if keys & training or "train" in splits:
            family.split = "train"
        elif keys & observed or "validation" in splits:
            family.split = "validation"
        else:
            family.split = "blind"
        if prior != {(family.name, family.split)}:
            changes.append({"family": family.name, "split": family.split,
                            "previous": [list(pair) for pair in sorted(prior)]})

    gaps.extend(dp.data_gaps(decks, families, links))
    gaps.append({"kind": "blind_candidates_only", "reason": "lineage_unverified",
                 "risks": ["retired_teacher_pool_205", "round1_arena_roster_unverified"]})
    for split in dp.SPLITS:
        if not any(family.split == split for family in families):
            gaps.append({"kind": "empty_split", "split": split})
    candidate = dp.partition_document(families, gaps, doc["source"], verified=True)
    candidate["provenance"] = {
        "baseline_normalized_sha256": hashlib.sha256(dp.dumps(doc).encode("utf-8")).hexdigest(),
        "threshold": threshold, "reprints": links, "exposures": exposures, "changes": changes,
        "cold_start_only": True, "blind_status": "candidate",
    }
    return candidate


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--meta", type=Path, default=dp.ROOT / dp.DEFAULT_META)
    parser.add_argument("--partition", type=Path, default=dp.ROOT / dp.DEFAULT_OUT)
    parser.add_argument("--threshold", type=float, default=dp.DEFAULT_THRESHOLD)
    parser.add_argument("--repair-out", type=Path, help="新建候选草案，拒绝覆盖任何已有文件")
    parser.add_argument("--trained", nargs="+", action="extend", default=[], help="额外已训练版本的牌表键")
    parser.add_argument("--diagnostic", nargs="+", action="extend", default=[], help="额外已诊断版本的牌表键")
    args = parser.parse_args(argv)
    try:
        pool = json.loads(args.meta.read_text(encoding="utf-8"))
        doc = json.loads(args.partition.read_text(encoding="utf-8"))
        rows = fact_rows()
        if args.repair_out:
            doc = repair_partition(pool, doc, rows, threshold=args.threshold,
                                   trained=args.trained, diagnostic=args.diagnostic)
        elif args.trained or args.diagnostic:
            raise ValueError("额外暴露记录须与 --repair-out 一起提供")
        report = audit_partition(pool, doc, rows, threshold=args.threshold)
        if args.repair_out and report["ok"]:
            with args.repair_out.open("x", encoding="utf-8", newline="\n") as output:
                output.write(dp.dumps(doc))
            report["splits"] = {s: sum(len(f["members"]) for f in doc["families"] if f["split"] == s)
                                for s in dp.SPLITS}
            report["blind_status"] = doc["provenance"]["blind_status"]
            report["cold_start_only"] = doc["provenance"]["cold_start_only"]
    except (OSError, KeyError, TypeError, ValueError) as exc:
        report = {"ok": False, "error": str(exc)}
    print(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False))
    return 0 if report["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
