"""验证补丁分流、衍生依赖、规格回读及面板刷新边界。"""
import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from league import card_impact, carddb
from league.cardgen import effects, generate
from gen_league_facts import refresh_stats, split_fingerprints


class CardImpactTests(unittest.TestCase):
    def test_impact_follows_aliases_once_and_splits_changes(self):
        self.assertEqual(card_impact.closure({"A"}, {"A": ["B"], "B": ["C"], "C": ["A"]}), {"A", "B", "C"})
        before = {"zh": {"cost": 2}, "en": {"text": "Draw a card."}}
        after = {"zh": {"cost": 1}, "en": before["en"]}
        delta = {"before": before, "after": after}
        self.assertEqual(card_impact.change_kind(delta), ["stats"])
        after["en"] = {"text": "Draw two cards."}
        self.assertEqual(card_impact.change_kind(delta), ["stats", "behavior"])

    def test_effect_shapes_preserve_trigger_target_and_magnitude(self):
        def read(text):
            return effects.analyze({"type": "MINION", "text": text})
        shape = read("Deathrattle: Deal 2 damage to a random enemy.")
        self.assertEqual(shape.family(), read("Deathrattle: Deal 5 damage to a random enemy.").family())
        self.assertNotEqual(shape.family(), read("Battlecry: Deal 2 damage to a random enemy.").family())
        self.assertNotEqual(shape.family(), read("Deathrattle: Deal 2 damage to a random enemy minion.").family())
        self.assertIsNone(read("Deathrattle: Deal 2 damage to a random enemy. Draw a card."))
        self.assertEqual(set(effects.SHAPES), set(generate.TEMPLATES))

    def test_spec_round_trip_and_real_generated_scenarios(self):
        facts = generate.load_facts(ROOT)
        with tempfile.TemporaryDirectory() as tmp:
            for cid in ("REV_845", "CORE_REV_845"):
                shape = effects.analyze(facts["en"][cid])
                prepared = shape.compile(cid, facts)
                spec = Path(tmp) / "example.tsv"
                spec.write_text(effects.spec_line(prepared) + "\n")
                self.assertEqual(generate.parse_spec(spec), [prepared])
                files, _ = generate.plan_card_files(prepared, facts)
                self.assertEqual(len(files), 2)
                for path, text in files.items():
                    self.assertEqual((ROOT / path).read_text(), text)
                with self.assertRaises(ValueError):
                    effects.Effect("deathrattle", "damage", "random_enemy", (("damage", "8"),)).compile(cid, facts)

    def test_refresh_preserves_private_snapshot_and_refuses_mixed_batch(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "base.json"
            rows = [{"id": "A", "dbf": 1, "tags": [[187, 1], [48, 3], [183, 7]]},
                    {"id": "B", "dbf": 2, "tags": [], "text": "Draw a card."}]
            snapshot = dict(rows[0], snapshot=True)
            path.write_text('{"cards":[\n' + ',\n'.join(map(json.dumps, [*rows, snapshot])) + '\n]}\n')
            source = {"A": {"type": "WEAPON", "dbfId": 1, "cost": 2, "health": 4},
                      "B": {"type": "SPELL", "dbfId": 2, "text": "Draw two cards."}}
            original = path.read_bytes()
            with self.assertRaises(ValueError):
                refresh_stats(path, {"A", "B"}, source, source)
            self.assertEqual(path.read_bytes(), original)
            self.assertEqual(refresh_stats(path, {"A"}, source, source), 1)
            self.assertEqual(refresh_stats(path, {"A"}, source, source), 0)
            updated, other, private = json.loads(path.read_bytes())["cards"]
            self.assertEqual(dict(updated["tags"]), {187: 4, 48: 2, 183: 7})
            self.assertEqual((other, private), (rows[1], snapshot))
            self.assertNotIn("behaviorFp", updated)
            self.assertEqual(split_fingerprints(path, source, source), 0)
