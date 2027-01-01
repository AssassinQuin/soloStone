"""按卡 ID 核对 ONNX 的 seen、冻结训练行与验证集未见输入。"""
from __future__ import annotations

import hashlib
import json
from pathlib import Path
from statistics import median

import numpy as np

from . import batches, corpus, checkpoints


def register(commands):
    cmd = commands.add_parser("exposure", help="audit seen cards in a local ONNX and its optional frozen corpus")
    cmd.add_argument("--model", required=True, type=Path, help="prefix of .onnx and trusted .pt")
    cmd.add_argument("--corpus", type=Path, help="original frozen training corpus")
    cmd.add_argument("--meta", type=Path, help="compare validation cards with both starting deck lists by deck_id")
    cmd.add_argument("--out", required=True, type=Path)
    cmd.set_defaults(work=run)


def seen_ids(ids, mask):
    mask = np.asarray(mask)
    if not ids or not all(ids) or len(set(ids)) != len(ids) or mask.shape != (len(ids),) or not np.isin(mask, [0, 1]).all():
        raise ValueError("invalid vocabulary or seen mask")
    return {key for key, flag in zip(ids, mask) if flag}


def starting_decks(meta):
    """使用模拟器的牌表键，兼容只有卡组代码的版本。"""
    from ..deck_partition import deck_key
    decks = {}
    for archetype in meta["archetypes"]:
        for v in archetype["versions"]:
            if not v.get("cards") or v.get("unmapped"):
                continue
            key = deck_key(v)
            cards = {c["id"] for c in v["cards"]}
            if decks.setdefault(key, cards) != cards:
                raise ValueError(f"conflicting deck lists for {key}")
    return decks


def deck_gaps(partition, decks, seen):
    """按主牌 ID 比较当前模型与全部训练牌表的覆盖，不读取盲测牌表的内容。"""
    groups = {name: [key for key, (_, split) in partition.deck_split.items() if split == name]
              for name in ("train", "validation")}
    training = set().union(*(decks[key] for key in groups["train"] if key in decks))
    result = {}
    for name, keys in groups.items():
        lists = [decks[key] for key in keys if key in decks]
        row = result[name] = {"matched": len(lists), "unmatched": len(keys) - len(lists)}
        for source, ids in (("model", seen), ("training_lists", training)):
            gaps = [len(cards - ids) for cards in lists]
            row[source] = {"complete": gaps.count(0), "median_missing": median(gaps) if gaps else None,
                           "distinct_missing": len(set().union(*lists) - ids)}
    return result


def sampling_pool(meta, partition, decks, seen):
    """按职业核对可补采的训练主牌表。同职业其他版本可能进入公开抽样，起手牌表覆盖不足以保证搜索无拒答。"""
    from ..deck_partition import deck_key
    groups = {}
    for archetype in meta["archetypes"]:
        keys = groups.setdefault(archetype["card_class"], set())
        for version in archetype["versions"]:
            if version.get("cards") and not version.get("unmapped"):
                keys.add(deck_key(version))
    report = {}
    for name, keys in groups.items():
        train = {key for key in keys if partition.deck_split.get(key, (None, None))[1] == "train"}
        if not train:
            continue
        missing = set().union(*(decks[key] for key in train)) - seen
        report[name] = {
            "covered_train_decks": sorted(key for key in train if decks[key] <= seen),
            "missing_train_ids": sorted(missing),
            "other_versions": bool(keys - train),
            "all_lists_covered_by_train": not missing and keys == train,
        }
    return report


def partition_stats(s, idx, vocab, seen, decks=None):
    """按决定去重。原始牌表行单列，不能从其他状态行推断某张卡是生成的。"""
    count = len(s.vocab)
    missing = np.array([key not in seen for key in s.vocab])
    absent = np.array([key not in vocab for key in s.vocab])
    if absent.any():
        raise ValueError("sample vocabulary contains ids outside the ONNX vocabulary")
    totals = {name: np.zeros(count, dtype=np.int64) for name in ("original_deck", "state", "action", "action_secondary")}
    hits = np.zeros(count, dtype=np.int64)
    origins = {}
    pairs_by_game = {}
    unseen = 0
    for start in range(0, len(idx), 4096):
        chunk = idx[start:start + 4096]
        def rows(offsets):
            lengths = offsets[chunk + 1] - offsets[chunk]
            owners = np.repeat(np.arange(len(chunk)), lengths)
            at = offsets[chunk][owners] + np.arange(len(owners)) - (lengths.cumsum() - lengths)[owners]
            return owners, at

        owner, at = rows(s.start)
        aowner, action = rows(s.astart)
        # 计数区在每个决定的状态行末尾。其他区域的 num[0] 也可能等于 8。
        original = (at >= s.start[chunk[owner] + 1] - s.counts[chunk[owner]]) & (s.num[at, 0] == 8)
        pairs = []
        for name, cards, parents in (
            ("original_deck", s.card[at[original]], owner[original]),
            ("state", s.card[at[~original]], owner[~original]),
            ("state", s.card2[at], owner),
            ("action", s.acard[action], aowner),
            ("action_secondary", s.acard2[action], aowner),
        ):
            valid = cards >= 0
            ids = cards[valid]
            totals[name] += np.bincount(ids, minlength=count)
            pairs.append(parents[valid] * count + ids)
        unique = np.unique(np.concatenate(pairs))
        ids = unique % count
        hits += np.bincount(ids, minlength=count)
        unseen += len(np.unique(unique[missing[ids]] // count))
        if decks is not None:
            # 同一 ID 在不同对局可能来自不同牌表。缺任一座牌表时不能断为牌表外。
            for pair in unique[missing[ids]]:
                decision, card = divmod(int(pair), count)
                game = s.game[chunk[decision]]
                if game not in pairs_by_game:
                    left, right = decks.get(s.my_deck[game]), decks.get(s.their_deck[game])
                    pairs_by_game[game] = None if left is None or right is None else left | right
                pool = pairs_by_game[game]
                key = s.vocab[card]
                field = "unknown" if pool is None else "listed" if key in pool else "outside"
                row = origins.setdefault(key, dict(unknown=0, listed=0, outside=0))
                row[field] += 1
        s.release()
    cards = {s.vocab[i]: {"decisions": int(hits[i]), "seen": not bool(missing[i]),
                          **{k: int(v[i]) for k, v in totals.items()}} for i in np.flatnonzero(hits)}
    return {"decisions": len(idx), "unseen_decisions": unseen, "distinct": len(cards),
            "unseen_by_deck": origins if decks is not None else None,
            "unindexed_rows": int(s.q_unindexed[idx].sum()) if s.q_unindexed is not None else None, "cards": cards}


def run(args):
    import onnx
    if args.meta and not args.corpus:
        raise ValueError("--meta requires --corpus")
    model = args.model.with_suffix(".onnx")
    raw = model.read_bytes()
    graph = onnx.load_model_from_string(raw)
    ids = next((p.value.splitlines() for p in graph.metadata_props if p.key == "card_vocab"), [])
    tensor = next((t for t in graph.graph.initializer if t.name == "seen"), None)
    if tensor is None:
        raise ValueError("ONNX has no seen initializer")
    seen = seen_ids(ids, onnx.numpy_helper.to_array(tensor))
    report = {"format": "solostone-exposure/1", "onnx_sha256": hashlib.sha256(raw).hexdigest(),
              "vocabulary": len(ids), "seen_ids": sorted(seen)}
    if args.corpus:
        locked = corpus.verify(args.corpus)
        saved = checkpoints.read_checkpoint(args.model.with_suffix(".pt"))
        locked.check_parent(saved, use="exposure")
        if saved["fit"].get("corpus_sha256") != locked.digest:
            raise ValueError("checkpoint was not fitted with this corpus")
        if seen_ids(saved["card_ids"], saved["state"]["seen"].numpy()) != seen:
            raise ValueError("checkpoint and ONNX disagree on seen cards")
        s = locked.load()
        train, valid, _, _, admission, _ = locked.divide(s)
        trained = {s.vocab[i] for i in batches.training_cards(s, train).tolist() if i >= 0}
        if trained - seen:
            raise ValueError("training cards missing from seen: " + str(sorted(trained - seen)[:10]))
        report.update(corpus_sha256=locked.digest, admission=admission, seen_outside_train=sorted(seen - trained))
        decks = None
        if args.meta:
            meta = args.meta.read_bytes()
            report["meta_sha256"] = hashlib.sha256(meta).hexdigest()
            parsed = json.loads(meta)
            decks = starting_decks(parsed)
            if locked.partition_file is not None:
                report["deck_gaps"] = deck_gaps(locked.partition_file, decks, seen)
                report["sampling_pool"] = sampling_pool(parsed, locked.partition_file, decks, seen)
        for name, selected in (("train", train), ("validation", valid)):
            stats = partition_stats(s, selected, set(ids), seen, decks if name == "validation" else None)
            report[name] = stats
            print(f"{name}: {stats['distinct']} cards, {stats['unseen_decisions']}/{stats['decisions']} decisions with unseen cards")
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("x", encoding="utf-8") as stream:
        json.dump(report, stream, ensure_ascii=False, indent=2, allow_nan=False)
        stream.write("\n")
    print(f"seen: {len(seen)}/{len(ids)} -> {args.out}")
    return 0
