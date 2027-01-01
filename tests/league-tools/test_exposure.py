"""冻结分区和 ONNX 未见卡归因的边界。"""
import sys
import unittest
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from league.train import vc_runtime  # noqa: F401

try:
    import torch
except ImportError:
    torch = None

if torch is not None:
    import numpy as np
    from league.train import exposure


@unittest.skipIf(torch is None, "needs torch")
class ExposureTests(unittest.TestCase):
    def test_sampling_pool_does_not_recommend_held_out_versions(self):
        meta = {"archetypes": [{"card_class": "Hunter", "versions": [
            {"deck_id": key, "cards": [{"id": card}]} for key, card in zip("abc", "XYZ")]}]}
        decks = exposure.starting_decks(meta)
        p = SimpleNamespace(deck_split={"a": ("a", "train"), "b": ("b", "train"), "c": ("c", "blind")})
        row = exposure.sampling_pool(meta, p, decks, {"X"})["Hunter"]
        self.assertEqual(row["covered_train_decks"], ["a"])
        self.assertEqual(row["missing_train_ids"], ["Y"])
        self.assertTrue(row["other_versions"])
        self.assertFalse(row["all_lists_covered_by_train"])
        p.deck_split["c"] = ("c", "train")
        self.assertTrue(exposure.sampling_pool(meta, p, decks, set("XYZ"))["Hunter"]["all_lists_covered_by_train"])

    def test_deck_gaps_exclude_blind_and_handle_missing_ids(self):
        decks = exposure.starting_decks({"archetypes": [{"versions": [
            {"code": "abc", "cards": [{"id": "A"}]},
            {"deck_id": "v", "cards": [{"id": "A"}, {"id": "B"}]},
            {"deck_id": "b", "cards": [{"id": "B"}]},
        ]}]})
        partition = SimpleNamespace(deck_split={"a9993e364706": ("a", "train"), "v": ("v", "validation"),
                                                "missing": ("m", "validation"), "b": ("b", "blind")})
        rows = exposure.deck_gaps(partition, decks, {"A", "B"})
        self.assertEqual(set(rows), {"train", "validation"})
        self.assertEqual(rows["train"]["matched"], 1)
        self.assertEqual(rows["validation"]["unmatched"], 1)
        self.assertEqual(rows["validation"]["model"]["complete"], 1)
        self.assertEqual(rows["validation"]["training_lists"]["median_missing"], 1)

    def test_validate_seen_mask(self):
        self.assertEqual(exposure.seen_ids(["A", "B"], [0, 1]), {"B"})
        for ids, mask in [(["A", "A"], [0, 1]), (["A"], [1, 0]), (["A"], [0.5]), ([], [])]:
            with self.assertRaises(ValueError):
                exposure.seen_ids(ids, mask)

    def test_rows_and_distinct_decisions(self):
        # 中间决定只在另一分区。第一个决定的状态和候选动作反复提到 B，只计一个未见决定。
        s = SimpleNamespace(vocab=["A", "B", "C"], start=np.array([0, 2, 3, 4]),
                            astart=np.array([0, 1, 2, 2]), counts=np.array([1, 0, 0]),
                            num=np.array([[8], [8], [0], [0]]), card=np.array([1, 0, 2, -1]),
                            card2=np.array([-1, -1, -1, 1]), acard=np.array([1, 2]),
                            acard2=np.array([1, -1]), q_unindexed=np.array([0, 10, 1]), release=lambda: None)
        result = exposure.partition_stats(s, np.array([0, 2]), set(s.vocab), {"A"})
        self.assertEqual(result["distinct"], 2)
        self.assertEqual(result["unseen_decisions"], 2)
        self.assertEqual(result["unindexed_rows"], 1)
        self.assertEqual(result["cards"]["A"]["original_deck"], 1)
        self.assertEqual(result["cards"]["B"], dict(decisions=2, seen=False, state=2,
                                                   original_deck=0, action=1, action_secondary=1))
        with self.assertRaisesRegex(ValueError, "outside"):
            exposure.partition_stats(s, np.array([0]), {"A"}, {"A"})
        s.game = np.array([0, 1, 2])
        s.my_deck, s.their_deck = ["d", "d", "d"], ["e", "f", "missing"]
        decks = {"d": {"A"}, "e": {"B"}, "f": {"A"}}
        stats = exposure.partition_stats(s, np.arange(3), set(s.vocab), {"A"}, decks)
        self.assertEqual(stats["unseen_by_deck"]["B"], dict(listed=1, unknown=1, outside=0))
        self.assertEqual(stats["unseen_by_deck"]["C"], dict(listed=0, unknown=0, outside=1))
