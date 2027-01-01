"""开发战术题中的卡牌引用映射。"""
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT))

from league.cardgen.bank_links import dev_questions  # noqa: E402
from league.tactical_bank import BANK_FORMAT  # noqa: E402


def question(rid, split, hand, board, legal):
    position = {
        "kind": "synthetic", "file": None, "step": None, "seat": 1,
        "builder": "state", "params": {"hand": {"1": hand, "2": []}, "board": board},
    }
    negative = rid.endswith("-neg")
    return {
        "id": rid, "archetype": "aggro", "polarity": "negative" if negative else "positive",
        "position": position, "rules_version": "test", "deck_version": {"1": None, "2": None},
        "deck_family": {"1": f"{rid}-a", "2": f"{rid}-b"}, "seed": 1,
        "legal": legal, "time_budget_ms": 1,
        "goal": {"kind": "lethal", "judge": "test", "params": {}},
        "pair": rid.removesuffix("-neg") + "-pos" if negative else None,
        "changes": [{"field": "hero.health", "from": 1, "to": 2}] if negative else [],
        "solutions": [] if negative else [["test"]], "stochastic": None,
        "isolation": {"split": split, "variant_of": None, "reviewed_failures": 0},
    }


def write_bank(root, name, questions):
    path = root / "data" / "league" / name
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({"format": BANK_FORMAT, "records": questions}), encoding="utf-8")
    return path


def pair(prefix, split="dev", hand=None, board=None, legal=None):
    values = dict(hand=hand or [], board=board or {"1": [], "2": []}, legal=legal or [])
    return [question(f"{prefix}-pos", split, **values), question(f"{prefix}-neg", split, **values)]


class DevQuestionTests(unittest.TestCase):
    def test_prefix_is_not_an_exact_card_id_match(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            write_bank(root, "tactical-sample-dev.json", pair(
                "Q", hand=["CS2_029"], legal=["1 PLAY_CARD CS2_029 -"]
            ))
            self.assertEqual(dev_questions(root, {"CS2_02", "CS2_029"}), {
                "CS2_02": [],
                "CS2_029": [
                    "tactical-sample-dev.json#Q-neg",
                    "tactical-sample-dev.json#Q-pos",
                ],
            })

    def test_blind_questions_are_excluded(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            write_bank(root, "tactical-sample-dev.json", pair(
                "Q", split="blind", hand=["BLIND_CARD"]
            ))
            self.assertEqual(dev_questions(root, {"BLIND_CARD"}), {"BLIND_CARD": []})

    def test_same_id_in_multiple_dev_questions_is_deduplicated_and_sorted(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            write_bank(root, "tactical-z-dev.json", pair(
                "Z", hand=["SHARED"], board={"1": [], "2": [{"card": "SHARED"}]},
                legal=["1 PLAY_CARD SHARED -"],
            ))
            write_bank(root, "tactical-a-dev.json", pair(
                "A", board={"1": [{"card": "SHARED"}], "2": []},
            ))
            self.assertEqual(dev_questions(root, {"SHARED"}), {
                "SHARED": [
                    "tactical-a-dev.json#A-neg",
                    "tactical-a-dev.json#A-pos",
                    "tactical-z-dev.json#Z-neg",
                    "tactical-z-dev.json#Z-pos",
                ]
            })


if __name__ == "__main__":
    unittest.main()
