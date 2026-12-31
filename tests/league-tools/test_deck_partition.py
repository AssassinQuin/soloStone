"""牌表分区草案：家族不跨分区、两次运行字节一致、计数守恒、稀缺层报缺口、近似清单不进分区、重印不自动归并。

合成的小对手池：每副牌表 15 种卡各 2 张，换掉 k 种卡得到与原表 Jaccard=(15-k)/(15+k) 的近亲；
换掉的卡按标签命名，不同标签的牌表互不相近。
"""
import contextlib
import io
import json
import sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import deck_partition as dp  # noqa: E402

from league_case import LeagueCase  # noqa: E402


def _deck(tag: str, swap: int = 0, prefix: str = "") -> dict:
    cards = {f"{prefix}C{i:02d}": 2 for i in range(15 - swap)}
    cards.update({f"{prefix}{tag}-N{i}": 2 for i in range(swap)})
    return cards


def _arch(slug: str, card_class: str, decks, playstyle=None, approx=None) -> dict:
    versions = [{"deck_id": deck_id, "code": code, "filter": "default", "games": 1,
                 "cards": [{"id": cid, "count": n} for cid, n in cards.items()]}
                for deck_id, cards, code in decks]
    arch = {"slug": slug, "card_class": card_class, "versions": versions, "card_ids": []}
    if playstyle:
        arch["playstyle"] = playstyle
    if approx:
        arch.update({"versions": [], "approx_source": "detail-page-tiles", "approx_unresolved": [],
                     "card_ids": approx})
    return arch


def _pool(*archetypes) -> dict:
    return {"schema": 2, "archetypes": list(archetypes), "unmapped": []}


def _gaps(doc: dict, kind: str) -> list:
    return [g for g in doc["gaps"] if g["kind"] == kind]


def _deck_splits(doc: dict) -> dict:
    return {member["deck"]: family["split"] for family in doc["families"] for member in family["members"]}


def _varied_pool() -> dict:
    """战士三个家族（每家三副近亲）加法师两个家族，再加一条近似清单。"""
    warrior = []
    for i in range(3):
        warrior += [_arch(f"w{i}a", "Warrior", [(f"w{i}a1", _deck(f"w{i}", 15), "c")]),
                    _arch(f"w{i}b", "Warrior", [(f"w{i}b1", _deck(f"w{i}", 14), "c"), (f"w{i}b2", _deck(f"w{i}", 13), "c")])]
    mage = [_arch("m0", "Mage", [("m01", _deck("m0", 15), "c"), ("m02", _deck("m0", 14), "c")]),
            _arch("m1", "Mage", [("m11", _deck("m1", 15), "c")])]
    approx = _arch("tiles", "Paladin", [], approx=["A_1", "A_2"])
    return _pool(*warrior, *mage, approx)


class DeckPartitionTests(LeagueCase):
    def test_identical_lists_across_archetypes_form_one_family(self):
        deck = _deck("a")
        pool = _pool(_arch("alpha", "Mage", [("d1", deck, "c1")]), _arch("beta", "Mage", [("d2", deck, "c2")]))
        doc = dp.run(pool).doc
        self.assertEqual([f["family"] for f in doc["families"]], ["alpha"])
        self.assertEqual(sorted(m["deck"] for m in doc["families"][0]["members"]), ["d1", "d2"])
        self.assertEqual(_gaps(doc, "merged_archetypes")[0]["families"],
                         [{"family": "alpha", "archetypes": ["alpha", "beta"]}])

    def test_family_never_spans_splits(self):
        result = dp.run(_varied_pool(), threshold=0.7, seed=5)
        doc = result.doc
        splits = _deck_splits(doc)
        decks = {deck.key: deck for family in result.families for deck in family.decks}
        keys = list(decks)
        for i, x in enumerate(keys):
            for y in keys[i + 1:]:
                same_class = decks[x].card_class == decks[y].card_class
                if same_class and dp.jaccard(decks[x].canonical, decks[y].canonical) >= 0.7:
                    self.assertEqual(splits[x], splits[y], (x, y))
        self.assertEqual(len(doc["families"]), 5)

    def test_two_runs_are_byte_identical(self):
        pool = _varied_pool()
        self.assertEqual(dp.dumps(dp.run(pool).doc), dp.dumps(dp.run(pool).doc))
        meta = self.tmp_path / "meta.json"
        meta.write_text(json.dumps(pool), encoding="utf-8")
        out = self.tmp_path / "draft.json"
        with contextlib.redirect_stdout(io.StringIO()):
            dp.main(["--meta", str(meta), "--out", str(out)])
            first = out.read_bytes()
            dp.main(["--meta", str(meta), "--out", str(out)])
        self.assertEqual(first, out.read_bytes())
        self.assertEqual(json.loads(first)["source"], str(meta))

    def test_counts_conserve(self):
        result = dp.run(_varied_pool(), threshold=0.7)
        doc = result.doc
        decks = [m["deck"] for f in doc["families"] for m in f["members"]]
        self.assertEqual(len(decks), 12)
        self.assertEqual(len(decks), len(set(decks)))
        per_split = Counter(f["split"] for f in doc["families"])
        self.assertEqual(sum(per_split.values()), len(doc["families"]))
        for row in result.sensitivity:
            self.assertEqual(row["train"] + row["validation"] + row["blind"], row["families"])
            self.assertEqual(row["train_decks"] + row["validation_decks"] + row["blind_decks"], 12)

    def test_class_with_fewer_than_two_train_decks_reports_gap(self):
        pool = _pool(_arch("solo", "Death Knight", [("dk1", _deck("dk"), "c")]),
                     _arch("pair", "Hunter", [("h1", _deck("h"), "c1"), ("h2", _deck("h2", 3), "c2")]))
        doc = dp.run(pool).doc
        self.assertEqual([g["stratum"] for g in _gaps(doc, "train_decks_shortfall")],
                         [["Death Knight", "unknown"]])

    def test_holdout_rolled_back_when_training_would_fall_below_minimum(self):
        pool = _pool(*[_arch(f"s{i}", "Shaman", [(f"d{i}", _deck(f"v{i}", 15), "c")]) for i in range(3)])
        doc = dp.run(pool, min_train_decks=3).doc
        self.assertEqual({f["split"] for f in doc["families"]}, {"train"})
        self.assertEqual(len(_gaps(doc, "holdout_shortfall")), 1)
        self.assertEqual(_gaps(doc, "train_decks_shortfall"), [])

    def test_approx_only_archetypes_stay_out_of_partition(self):
        pool = _pool(_arch("real", "Mage", [("m1", _deck("m"), "c")]),
                     _arch("approx-only", "Paladin", [], approx=["A_1", "A_2"]))
        doc = dp.run(pool).doc
        self.assertEqual([f["family"] for f in doc["families"]], ["real"])
        gap = _gaps(doc, "approx_only")
        self.assertEqual(len(gap), 1)
        self.assertEqual((gap[0]["slug"], gap[0]["cards"]), ("approx-only", 2))

    def test_family_members_share_one_split(self):
        doc = dp.run(_varied_pool(), threshold=0.7).doc
        for family in doc["families"]:
            self.assertIn(family["split"], dp.SPLITS)
            self.assertGreaterEqual(len(family["members"]), 1)
        splits = _deck_splits(doc)
        self.assertEqual(splits["w0b1"], splits["w0b2"])
        self.assertEqual(splits["m01"], splits["m02"])

    def test_reprints_merge_only_with_a_map(self):
        deck_a = _deck("a")
        deck_b = dict(deck_a)
        deck_b["CORE_C00"] = deck_b.pop("C00")
        pool = _pool(_arch("alpha", "Mage", [("d1", deck_a, "c1")]), _arch("beta", "Mage", [("d2", deck_b, "c2")]))
        doc = dp.run(pool, threshold=0.95).doc
        self.assertEqual(len(doc["families"]), 2)
        self.assertEqual({f["reprint_merge"] for f in doc["families"]}, {"unverified"})
        self.assertEqual(_gaps(doc, "reprint_candidates")[0]["pairs"], [["C00", "CORE_C00"]])
        doc = dp.run(pool, threshold=0.95, reprints={"CORE_C00": "C00"}).doc
        self.assertEqual(len(doc["families"]), 1)
        self.assertEqual(doc["families"][0]["reprint_merge"], "verified")
        self.assertIn(["CORE_C00", 2], doc["families"][0]["members"][1]["cards"])

    def test_different_classes_never_merge(self):
        deck = _deck("a")
        pool = _pool(_arch("alpha", "Mage", [("d1", deck, "c1")]), _arch("beta", "Priest", [("d2", deck, "c2")]))
        self.assertEqual(len(dp.run(pool).doc["families"]), 2)

    def test_sensitivity_rows_cover_three_thresholds(self):
        result = dp.run(_varied_pool())
        self.assertEqual([r["threshold"] for r in result.sensitivity], [0.7, 0.8, 0.9])
        counts = [r["families"] for r in result.sensitivity]
        self.assertEqual(counts, sorted(counts))
        self.assertLess(counts[0], counts[2])

    def test_holdout_quotas_on_a_large_class(self):
        pool = _pool(*[_arch(f"a{i:02d}", "Warrior", [(f"d{i}", _deck(f"v{i}", 15), "c")]) for i in range(20)])
        result = dp.run(pool)
        self.assertEqual(Counter(f.split for f in result.families), {"train": 14, "validation": 2, "blind": 4})
        self.assertEqual(len(result.doc["families"]), 20)

    def test_slug_split_into_several_families_gets_numbered_names(self):
        pool = _pool(_arch("shadow", "Priest", [("d1", _deck("a", 15), "c1"), ("d2", _deck("b", 15), "c2")]))
        doc = dp.run(pool).doc
        self.assertEqual([f["family"] for f in doc["families"]], ["shadow", "shadow#2"])

    def test_archetype_granularity_merges_on_any_pair(self):
        pool = _pool(_arch("alpha", "Mage", [("a1", _deck("a", 15), "c1"), ("a2", _deck("far", 15), "c2")]),
                     _arch("beta", "Mage", [("b1", _deck("a", 14), "c3")]))
        self.assertEqual(len(dp.run(pool, granularity="deck").doc["families"]), 2)
        doc = dp.run(pool, granularity="archetype").doc
        self.assertEqual([f["family"] for f in doc["families"]], ["alpha"])
        self.assertEqual(len(doc["families"][0]["members"]), 3)

    def test_playstyle_is_used_when_present(self):
        pool = _pool(_arch("aggro", "Rogue", [("r1", _deck("x", 15), "c1")], playstyle="aggro"),
                     _arch("ctrl", "Rogue", [("r2", _deck("y", 15), "c2")], playstyle="control"))
        result = dp.run(pool)
        self.assertEqual(sorted(f.playstyle for f in result.families), ["aggro", "control"])
        self.assertEqual(_gaps(result.doc, "playstyle_unknown"), [])
        self.assertIn("打法 × 分区", dp.summarize(result))

    def test_archetype_spread_over_splits_is_reported(self):
        a = dp.Deck("d1", "x", "Mage", "unknown", _deck("a"), _deck("a"), "default", 1)
        b = dp.Deck("d2", "x", "Mage", "unknown", _deck("b", 15), _deck("b", 15), "default", 1)
        together = [dp.Family("x", "Mage", "unknown", ["x"], [a], "blind"),
                    dp.Family("x#2", "Mage", "unknown", ["x"], [b], "train")]
        gaps = dp.data_gaps([a, b], together, None)
        self.assertEqual([g for g in gaps if g["kind"] == "archetype_across_splits"],
                         [{"kind": "archetype_across_splits",
                           "archetypes": [{"archetype": "x", "families": [["x", "blind", 1], ["x#2", "train", 1]]}]}])
        same = [dp.Family("x", "Mage", "unknown", ["x"], [a], "blind"),
                dp.Family("x#2", "Mage", "unknown", ["x"], [b], "blind")]
        self.assertEqual([g for g in dp.data_gaps([a, b], same, None) if g["kind"] == "archetype_across_splits"], [])

    def test_main_writes_a_draft_document(self):
        pool = _varied_pool()
        meta = self.tmp_path / "meta.json"
        meta.write_text(json.dumps(pool), encoding="utf-8")
        out = self.tmp_path / "draft.json"
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(dp.main(["--meta", str(meta), "--out", str(out)]), 0)
        doc = json.loads(out.read_text(encoding="utf-8"))
        self.assertEqual((doc["format"], doc["status"]), ("solostone-deck-partition/1", "draft"))
        self.assertEqual(sorted(doc), ["families", "format", "gaps", "source", "status"])
        self.assertEqual(sorted(doc["families"][0]), ["card_class", "family", "members", "reprint_merge", "split"])
        self.assertEqual(sorted(doc["families"][0]["members"][0]), ["cards", "deck"])
