"""牌表分区草案：对手池 → 牌表家族 → 训练/验证/盲测。

家族在职业内按牌表相似度聚类：卡牌多重集的加权 Jaccard（各卡张数取小之和除以取大之和）到阈值就并，
单链接。重印版本不自动归并，--reprints 由调用方提供已核实的映射。已有草案的身份核对和
防泄漏修订通过 deck_partition_audit 执行，避免重新抽取已参与训练的家族。
分区把盲测、验证的家族配额按最大余数法分到职业×打法层，层内固定种子洗牌选取，再核对训练区留够
牌表，不够的退回并记进 gaps。打法标签池文件里没有就按 unknown 分层并登记缺口。
status 固定 draft：哪副牌表进盲测由负责人定，这里只给一份可复现的草案。

牌表键跟随 sim/league/Decks.cs：有 deck_id 用 deck_id，没有就用卡组代码 sha1 的前 12 位。
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import random
import sys
from collections import Counter, defaultdict
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

from league.metapool import CLASSES  # noqa: E402

FORMAT = "solostone-deck-partition/1"
DEFAULT_META = "data/league/wild-meta-2026-12.json"
DEFAULT_OUT = "data/league/deck-partition-draft.json"
SENSITIVITY = (0.7, 0.8, 0.9)
DEFAULT_THRESHOLD = 0.8
DEFAULT_BLIND = 0.2
DEFAULT_VALIDATION = 0.1
DEFAULT_SEED = 1
MIN_TRAIN_DECKS = 2
SPLITS = ("train", "validation", "blind")
UNKNOWN_PLAYSTYLE = "unknown"
REPRINT_PREFIXES = ("CORE_", "VAN_")
OWNER_FILTERS = ("owner", "local")
FULL_DECK_SIZE = 30


def deck_key(version: dict) -> str:
    """牌表的键：deck_id，没有就用卡组代码 sha1 的前 12 位，与模拟器和样本文件里的牌表号同一口径。"""
    if version.get("deck_id"):
        return str(version["deck_id"])
    return hashlib.sha1(version["code"].encode("utf-8")).hexdigest()[:12]


def deck_multiset(version: dict, reprints: dict[str, str] | None = None) -> dict[str, int]:
    """主牌表的卡牌多重集；备牌不计，分区只看主牌。给了重印映射就把重印 ID 换成原版再算相似度。"""
    out: dict[str, int] = {}
    for card in version.get("cards") or []:
        cid, n = (card["id"], card["count"]) if isinstance(card, dict) else (card[0], card[1])
        if reprints:
            cid = reprints.get(cid, cid)
        out[cid] = out.get(cid, 0) + int(n)
    return out


def jaccard(a: dict[str, int], b: dict[str, int]) -> float:
    """加权 Jaccard：各卡张数取小之和除以取大之和。空表之间算 0，空表不互相粘成家族。"""
    inter = sum(min(n, b.get(k, 0)) for k, n in a.items())
    union = sum(max(n, b.get(k, 0)) for k, n in a.items()) + sum(n for k, n in b.items() if k not in a)
    return inter / union if union else 0.0


@dataclass
class Deck:
    key: str
    slug: str
    card_class: str
    playstyle: str
    multiset: dict[str, int]        # 牌表原样的卡牌多重集，写进 members
    canonical: dict[str, int]       # 归并重印后的，只用来算相似度
    filter: str
    games: int


@dataclass
class Family:
    name: str
    card_class: str
    playstyle: str
    archetypes: list[str]
    decks: list[Deck]
    split: str = "train"


def collect_decks(pool: dict, reprints: dict[str, str] | None = None) -> tuple[list[Deck], list[dict]]:
    """取全部成型牌表。只有近似清单的原型不取，登记缺口；同一副牌表出现两次只留第一副。"""
    decks: list[Deck] = []
    gaps: list[dict] = []
    seen: set[str] = set()
    for arch in sorted(pool.get("archetypes") or [], key=lambda a: a["slug"]):
        slug, card_class = arch["slug"], arch.get("card_class", "")
        versions = arch.get("versions") or []
        if not versions:
            card_ids = arch.get("card_ids") or []
            gaps.append({"kind": "approx_only" if arch.get("approx_source") or card_ids else "empty_archetype",
                         "slug": slug, "card_class": card_class, "cards": len(card_ids),
                         "approx_source": arch.get("approx_source"),
                         "approx_unresolved": arch.get("approx_unresolved") or []})
            continue
        playstyle = arch.get("playstyle") or UNKNOWN_PLAYSTYLE
        for version in versions:
            key = deck_key(version)
            if key in seen:
                gaps.append({"kind": "duplicate_deck_key", "slug": slug, "deck": key})
                continue
            seen.add(key)
            decks.append(Deck(key, slug, card_class, playstyle, deck_multiset(version),
                              deck_multiset(version, reprints), version.get("filter") or "",
                              version.get("games") or 0))
    return decks, gaps


def _link(items: list, linked) -> list[list]:
    """单链接：linked(x, y) 为真的项并成一组，组按最小成员下标排，组内保持原顺序。"""
    parent = list(range(len(items)))

    def find(i: int) -> int:
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for i in range(len(items)):
        for j in range(i + 1, len(items)):
            if linked(items[i], items[j]):
                parent[find(i)] = find(j)
    groups: dict[int, list] = {}
    for i, item in enumerate(items):
        groups.setdefault(find(i), []).append(item)
    return [groups[root] for root in sorted(groups)]


def _name_families(card_class: str, groups: list[list[Deck]]) -> list[Family]:
    """家族名取牌表最多的原型 slug（并列取字母序小的）；一个原型拆成几个家族时，最大的留裸名，其余加 #2、#3。"""
    dominant = []
    for group in groups:
        count = Counter(deck.slug for deck in group)
        dominant.append(sorted(count.items(), key=lambda kv: (-kv[1], kv[0]))[0][0])
    by_slug: dict[str, list[int]] = defaultdict(list)
    for i, slug in enumerate(dominant):
        by_slug[slug].append(i)
    names: list[str | None] = [None] * len(groups)
    for slug, indices in by_slug.items():
        indices.sort(key=lambda i: (-len(groups[i]), min(deck.key for deck in groups[i])))
        names[indices[0]] = slug
        for k, i in enumerate(indices[1:], start=2):
            names[i] = f"{slug}#{k}"
    families = []
    for group, name in zip(groups, names):
        group = sorted(group, key=lambda deck: deck.key)
        playstyles = sorted({deck.playstyle for deck in group})
        families.append(Family(name, card_class, playstyles[0] if len(playstyles) == 1 else UNKNOWN_PLAYSTYLE,
                               sorted({deck.slug for deck in group}), group))
    return families


def cluster(decks: list[Deck], threshold: float, granularity: str = "deck") -> list[Family]:
    """同职业内单链接聚类。deck 以牌表为节点；archetype 以原型为节点，两原型间任一对牌表到阈值就并。"""
    by_class: dict[str, list[Deck]] = defaultdict(list)
    for deck in decks:
        by_class[deck.card_class].append(deck)
    families: list[Family] = []
    for card_class in sorted(by_class):
        members = by_class[card_class]
        if granularity == "archetype":
            by_slug: dict[str, list[Deck]] = defaultdict(list)
            for deck in members:
                by_slug[deck.slug].append(deck)
            slugs = sorted(by_slug)

            def linked(s: str, t: str) -> bool:
                return any(jaccard(x.canonical, y.canonical) >= threshold for x in by_slug[s] for y in by_slug[t])

            groups = [[deck for slug in group for deck in by_slug[slug]] for group in _link(slugs, linked)]
        else:
            groups = _link(members, lambda x, y: jaccard(x.canonical, y.canonical) >= threshold)
        families.extend(_name_families(card_class, groups))
    return families


def _round_half_up(x: float) -> int:
    return int(math.floor(x + 0.5))


def apportion(total: int, sizes: dict) -> dict:
    """最大余数法：把 total 个配额按各层规模比例分下去，余数相同按层名排。"""
    n = sum(sizes.values())
    if n == 0 or total <= 0:
        return {k: 0 for k in sizes}
    total = min(total, n)
    raw = {k: sizes[k] * total / n for k in sizes}
    base = {k: int(math.floor(raw[k])) for k in sizes}
    left = total - sum(base.values())
    for k in sorted(sizes, key=lambda k: (-(raw[k] - base[k]), str(k)))[:left]:
        base[k] += 1
    return base


def _pick(names: list[str], count: int, rng: random.Random) -> list[str]:
    order = sorted(names)
    rng.shuffle(order)
    return order[:count]


def assign_splits(families: list[Family], *, blind_frac: float, valid_frac: float, seed: int,
                  min_train_decks: int) -> tuple[dict[str, str], list[dict]]:
    """职业×打法分层分配：配额按最大余数法下到层，层内固定种子洗牌选盲测、再选验证；
    选完核对训练区至少留 min_train_decks 副牌表且至少一个家族，不够的按选取顺序倒序退回训练。"""
    split = {family.name: "train" for family in families}
    gaps: list[dict] = []
    strata: dict[tuple, list[Family]] = defaultdict(list)
    for family in families:
        strata[(family.card_class, family.playstyle)].append(family)
    sizes = {stratum: len(members) for stratum, members in strata.items()}
    n = len(families)
    quota_blind = apportion(_round_half_up(n * blind_frac), sizes)
    quota_valid = apportion(_round_half_up(n * valid_frac), sizes)
    for stratum in sorted(strata, key=str):
        members = sorted(strata[stratum], key=lambda f: f.name)
        names = [family.name for family in members]
        size = {family.name: len(family.decks) for family in members}
        tag = f"{seed}|{stratum[0]}|{stratum[1]}"
        blind = _pick(names, quota_blind[stratum], random.Random(f"{tag}|blind"))
        validation = _pick([name for name in names if name not in blind], quota_valid[stratum],
                           random.Random(f"{tag}|validation"))
        for name in blind:
            split[name] = "blind"
        for name in validation:
            split[name] = "validation"

        def train_decks() -> int:
            return sum(size[name] for name in names if split[name] == "train")

        def train_families() -> int:
            return sum(1 for name in names if split[name] == "train")

        rolled_back: list[str] = []
        for name in reversed(validation + blind):
            if train_decks() >= min_train_decks and train_families() >= 1:
                break
            split[name] = "train"
            rolled_back.append(name)
        if rolled_back:
            gaps.append({"kind": "holdout_shortfall", "stratum": list(stratum),
                         "rolled_back": rolled_back, "min_train_decks": min_train_decks})
        if train_decks() < min_train_decks:
            gaps.append({"kind": "train_decks_shortfall", "stratum": list(stratum),
                         "train_decks": train_decks(), "families": len(members)})
    return split, gaps


def data_gaps(decks: list[Deck], families: list[Family], reprints: dict[str, str] | None) -> list[dict]:
    """数据本身的缺口：打法标签、重印候选、同内容牌表、短牌表、负责人牌表、未知职业、并进来的原型、被拆散的原型。"""
    gaps: list[dict] = []
    unknown = [deck for deck in decks if deck.playstyle == UNKNOWN_PLAYSTYLE]
    if unknown:
        gaps.append({"kind": "playstyle_unknown", "decks": len(unknown),
                     "families": sum(1 for f in families if f.playstyle == UNKNOWN_PLAYSTYLE)})
    for family in families:
        playstyles = sorted({deck.playstyle for deck in family.decks})
        if len(playstyles) > 1:
            gaps.append({"kind": "mixed_playstyle", "family": family.name, "playstyles": playstyles})
    ids = {cid for deck in decks for cid in deck.multiset}
    pairs = []
    for cid in sorted(ids):
        for prefix in REPRINT_PREFIXES:
            if cid.startswith(prefix) and cid[len(prefix):] in ids:
                pairs.append([cid[len(prefix):], cid])
    if pairs:
        gaps.append({"kind": "reprint_candidates", "pairs": pairs, "merged": bool(reprints)})
    same: dict[tuple, list[list[str]]] = defaultdict(list)
    for deck in decks:
        same[tuple(sorted(deck.multiset.items()))].append([deck.slug, deck.key])
    groups = [v for v in same.values() if len(v) > 1]
    if groups:
        gaps.append({"kind": "identical_lists", "groups": groups})
    short = [[deck.slug, deck.key, sum(deck.multiset.values())] for deck in decks
             if 0 < sum(deck.multiset.values()) < FULL_DECK_SIZE]
    if short:
        gaps.append({"kind": "short_deck_list", "decks": short})
    owner = [[deck.slug, deck.key, deck.filter] for deck in decks if deck.filter in OWNER_FILTERS]
    if owner:
        gaps.append({"kind": "owner_decks", "decks": owner})
    unknown_classes = sorted({deck.card_class for deck in decks} - set(CLASSES))
    if unknown_classes:
        gaps.append({"kind": "unknown_class", "card_classes": unknown_classes})
    merged = [{"family": family.name, "archetypes": family.archetypes}
              for family in families if len(family.archetypes) > 1]
    if merged:
        gaps.append({"kind": "merged_archetypes", "families": merged})
    # 池文件的原型被拆进不同分区：按这个阈值它不算整体留出，负责人要么接受，要么换阈值或 granularity。
    by_archetype: dict[str, list[Family]] = defaultdict(list)
    for family in families:
        for slug in family.archetypes:
            by_archetype[slug].append(family)
    across = []
    for slug in sorted(by_archetype):
        members = by_archetype[slug]
        if len({family.split for family in members}) > 1:
            across.append({"archetype": slug,
                           "families": [[f.name, f.split, len(f.decks)] for f in members]})
    if across:
        gaps.append({"kind": "archetype_across_splits", "archetypes": across})
    return gaps


@dataclass
class Result:
    doc: dict
    families: list[Family]
    sensitivity: list[dict]
    params: dict


def partition_document(families: list[Family], gaps: list[dict], source: str, *, verified: bool) -> dict:
    """按原始牌表卡号序列化已分组、分区的家族。"""
    return {
        "format": FORMAT,
        "status": "draft",
        "source": source,
        "families": [{"family": family.name, "card_class": family.card_class, "split": family.split,
                      "reprint_merge": "verified" if verified else "unverified",
                      "members": [{"deck": deck.key, "cards": [[cid, n] for cid, n in sorted(deck.multiset.items())]}
                                  for deck in family.decks]}
                     for family in families],
        "gaps": sorted(gaps, key=lambda g: (g["kind"], json.dumps(g, ensure_ascii=False, sort_keys=True))),
    }


def run(pool: dict, *, threshold: float = DEFAULT_THRESHOLD, blind: float = DEFAULT_BLIND,
        validation: float = DEFAULT_VALIDATION, seed: int = DEFAULT_SEED,
        min_train_decks: int = MIN_TRAIN_DECKS, granularity: str = "deck",
        reprints: dict[str, str] | None = None, source: str = DEFAULT_META,
        sensitivity: tuple = SENSITIVITY) -> Result:
    """聚类、分区、登记缺口，再按三档阈值各算一遍家族数与分区数，产出约定格式的文档。"""
    decks, gaps = collect_decks(pool, reprints)
    families = cluster(decks, threshold, granularity)
    split, split_gaps = assign_splits(families, blind_frac=blind, valid_frac=validation, seed=seed,
                                      min_train_decks=min_train_decks)
    for family in families:
        family.split = split[family.name]
    gaps += split_gaps + data_gaps(decks, families, reprints)
    families.sort(key=lambda f: (f.card_class, f.name))
    doc = partition_document(families, gaps, source, verified=bool(reprints))
    sens = []
    for t in sensitivity:
        fams = cluster(decks, t, granularity)
        sp, _ = assign_splits(fams, blind_frac=blind, valid_frac=validation, seed=seed,
                              min_train_decks=min_train_decks)
        row = {"threshold": t, "families": len(fams)}
        for s in SPLITS:
            row[s] = sum(1 for f in fams if sp[f.name] == s)
            row[f"{s}_decks"] = sum(len(f.decks) for f in fams if sp[f.name] == s)
        sens.append(row)
    params = {"threshold": threshold, "granularity": granularity, "blind": blind, "validation": validation,
              "seed": seed, "min_train_decks": min_train_decks, "reprints": bool(reprints)}
    return Result(doc, families, sens, params)


def dumps(doc: dict) -> str:
    return json.dumps(doc, ensure_ascii=False, indent=1) + "\n"


def _table(rows: list[list], widths: list[int] | None = None) -> list[str]:
    widths = widths or [max(len(str(r[i])) for r in rows) for i in range(len(rows[0]))]
    return ["  " + "  ".join(str(cell).ljust(w) for cell, w in zip(row, widths)).rstrip() for row in rows]


def summarize(result: Result) -> str:
    """汇总：参数、敏感性表、各分区、各职业、各打法类型的家族数与牌表数，缺口清单，家族明细。"""
    doc, families, p = result.doc, result.families, result.params
    n_decks = sum(len(f.decks) for f in families)
    lines = [f"牌表分区草案  format={doc['format']}  status={doc['status']}  source={doc['source']}",
             f"参数  threshold={p['threshold']}  granularity={p['granularity']}  blind={p['blind']}  "
             f"validation={p['validation']}  seed={p['seed']}  min_train_decks={p['min_train_decks']}  "
             f"reprint_merge={'verified' if p['reprints'] else 'unverified'}",
             f"家族 {len(families)}  牌表 {n_decks}"]
    rows = [["threshold", "families", *SPLITS, "train_decks", "validation_decks", "blind_decks"]]
    for r in result.sensitivity:
        rows.append([r["threshold"], r["families"], r["train"], r["validation"], r["blind"],
                     r["train_decks"], r["validation_decks"], r["blind_decks"]])
    lines.append("阈值敏感性（同参数重算）")
    lines += _table(rows)
    rows = [["split", "families", "decks"]]
    for s in SPLITS:
        rows.append([s, sum(1 for f in families if f.split == s), sum(len(f.decks) for f in families if f.split == s)])
    lines.append("分区汇总")
    lines += _table(rows)
    classes = sorted({f.card_class for f in families})
    rows = [["card_class", *SPLITS]]
    for c in classes:
        rows.append([c] + [f"{sum(1 for f in families if f.card_class == c and f.split == s)}/"
                           f"{sum(len(f.decks) for f in families if f.card_class == c and f.split == s)}"
                           for s in SPLITS])
    rows.append(["all"] + [f"{sum(1 for f in families if f.split == s)}/{sum(len(f.decks) for f in families if f.split == s)}"
                           for s in SPLITS])
    lines.append("职业 × 分区（家族数/牌表数）")
    lines += _table(rows)
    playstyles = sorted({f.playstyle for f in families})
    rows = [["playstyle", *SPLITS]]
    for ps in playstyles:
        rows.append([ps] + [f"{sum(1 for f in families if f.playstyle == ps and f.split == s)}/"
                            f"{sum(len(f.decks) for f in families if f.playstyle == ps and f.split == s)}"
                            for s in SPLITS])
    lines.append("打法 × 分区（家族数/牌表数）")
    lines += _table(rows)
    gaps = doc["gaps"]
    lines.append(f"缺口 {len(gaps)} 条")
    for g in gaps:
        detail = {k: v for k, v in g.items() if k != "kind"}
        lines.append(f"  {g['kind']}  {json.dumps(detail, ensure_ascii=False, sort_keys=True)}")
    lines.append("家族明细")
    rows = [["card_class", "family", "split", "decks", "archetypes"]]
    for f in families:
        rows.append([f.card_class, f.name, f.split, len(f.decks), ",".join(f.archetypes)])
    lines += _table(rows)
    return "\n".join(lines)


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description="牌表分区草案：对手池按职业内牌表相似度聚成家族，再分到训练/验证/盲测。")
    ap.add_argument("--meta", default=str(ROOT / DEFAULT_META), help="对手池 JSON")
    ap.add_argument("--out", default=str(ROOT / DEFAULT_OUT), help="草案输出路径")
    ap.add_argument("--threshold", type=float, default=DEFAULT_THRESHOLD, help="家族归并的 Jaccard 阈值")
    ap.add_argument("--granularity", choices=("deck", "archetype"), default="deck",
                    help="deck 以牌表为聚类节点；archetype 以原型为节点，任一对牌表到阈值就并")
    ap.add_argument("--blind", type=float, default=DEFAULT_BLIND, help="盲测家族占比")
    ap.add_argument("--validation", type=float, default=DEFAULT_VALIDATION, help="验证家族占比")
    ap.add_argument("--seed", type=int, default=DEFAULT_SEED, help="层内洗牌的种子")
    ap.add_argument("--min-train-decks", type=int, default=MIN_TRAIN_DECKS,
                    help="每层训练区至少留的牌表数，不够就把留出的家族退回")
    ap.add_argument("--reprints", default=None, help="重印到原版的映射 JSON（{重印 ID: 原版 ID}），给了才归并")
    ap.add_argument("--sensitivity", type=float, nargs="+", default=list(SENSITIVITY), help="敏感性表的阈值档")
    ap.add_argument("--no-write", action="store_true", help="只打印汇总，不落盘")
    args = ap.parse_args(argv)
    meta = Path(args.meta)
    pool = json.loads(meta.read_text(encoding="utf-8"))
    reprints = json.loads(Path(args.reprints).read_text(encoding="utf-8")) if args.reprints else None
    try:
        source = meta.resolve().relative_to(ROOT).as_posix()
    except ValueError:
        source = args.meta
    result = run(pool, threshold=args.threshold, blind=args.blind, validation=args.validation, seed=args.seed,
                 min_train_decks=args.min_train_decks, granularity=args.granularity, reprints=reprints,
                 source=source, sensitivity=tuple(args.sensitivity))
    print(summarize(result))
    if not args.no_write:
        with open(args.out, "w", encoding="utf-8", newline="\n") as f:
            f.write(dumps(result.doc))
        print(f"wrote {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
