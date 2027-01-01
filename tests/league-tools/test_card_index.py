"""批量事实索引与生成器定义冲突的回归测试。"""
import contextlib
import io
import json
from unittest.mock import patch
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT))

from league import carddb, pool_audit  # noqa: E402
from league.cardgen import generate, skeleton  # noqa: E402


def write_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value), encoding="utf-8")


def seed_facts(root):
    """同时构造基础文件本体、基础 overlay 与 Wild overlay。"""
    write_json(root / "facts/violet-hold-2026-09.json", {
        "cards": [{"id": "BASE_B", "dbf": 12}],
        "overlay": {"cards": [
            {"id": "BASE_A", "dbf": 11, "fp": "basefp000001"},
            {"id": "BASE_B", "dbf": 99, "snapshot": True},
        ]},
    })
    write_json(root / "facts/league/wild.json", {"overlay": {"cards": [
        {"id": "WILD_A", "dbf": 21, "fp": "wildfp000001"},
        {"id": "WILD_B", "dbf": 22},
    ]}})
    return carddb.paths(root)


class CardIndexTests(unittest.TestCase):
    def test_ours_includes_all_definition_ids_but_versions_only_pinned_rows(self):
        with tempfile.TemporaryDirectory() as tmp:
            p = seed_facts(Path(tmp))
            ids, _, _ = carddb.ours(p)
            self.assertEqual(ids, {"BASE_A", "BASE_B", "WILD_A", "WILD_B"})
            self.assertEqual(set(carddb.fact_versions(p)), {"BASE_A", "WILD_A"})

    def test_load_facts_base_contains_file_and_overlay_rows(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            seed_facts(root)
            base = generate.load_facts(root)["base"]
            self.assertEqual(set(base), {"BASE_A", "BASE_B"})
            self.assertEqual(base["BASE_A"]["fp"], "basefp000001")
            self.assertEqual(base["BASE_B"]["dbf"], 12)

    def test_overlays_reject_duplicate_ids_and_duplicate_positive_dbfs(self):
        cases = (
            # 同 ID 跨基础区段重复
            ([{"id": "DUP", "dbf": 1}], [{"id": "DUP", "dbf": 1}], []),
            # 同 ID 跨基础与 Wild 重复
            ([{"id": "DUP", "dbf": 1}], [], [{"id": "DUP", "dbf": 2}]),
            # 不同 ID 不能指向同一个正 dbf
            ([{"id": "LEFT", "dbf": 77}], [], [{"id": "RIGHT", "dbf": 77}]),
        )
        for base_rows, base_overlay, wild_rows in cases:
            with self.subTest(base_rows=base_rows, base_overlay=base_overlay, wild_rows=wild_rows):
                with tempfile.TemporaryDirectory() as tmp:
                    root = Path(tmp)
                    write_json(root / "facts/violet-hold-2026-09.json", {
                        "cards": base_rows, "overlay": {"cards": base_overlay}})
                    write_json(root / "facts/league/wild.json", {"overlay": {"cards": wild_rows}})
                    with self.assertRaises(ValueError):
                        carddb.ours(carddb.paths(root))

    def test_render_derives_dbf_and_fp_from_either_definition_overlay(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            seed_facts(root)
            facts = generate.load_facts(root)
            facts["en"] = {
                "BASE_A": {"id": "BASE_A", "dbfId": 11, "name": "Base A", "type": "MINION"},
                "WILD_A": {"id": "WILD_A", "dbfId": 21, "name": "Wild A", "type": "MINION"},
            }
            facts["zh"] = {}
            for cid, dbf, fp in (("BASE_A", 11, "basefp000001"), ("WILD_A", 21, "wildfp000001")):
                with self.subTest(cid=cid):
                    text, reason = generate.render_engine_card({
                        "id": cid, "dbf": 0, "fp": "", "template": "minion-keywords",
                        "params": {"keywords": "none"},
                    }, facts)
                    self.assertEqual(reason, [])
                    self.assertIn(f'[LeagueCard("{cid}", {dbf}, Version = "{fp}")]', text)

    def test_render_rejects_explicit_dbf_or_fp_that_conflicts_with_facts(self):
        facts = {
            "wild": {"CARD_A": {"id": "CARD_A", "dbf": 31, "fp": "factsfp000001"}},
            "base": {}, "en": {"CARD_A": {"id": "CARD_A", "name": "Card A", "type": "MINION"}}, "zh": {},
        }
        base = {"id": "CARD_A", "dbf": 0, "fp": "", "template": "minion-keywords", "params": {"keywords": "none"}}
        for field, value in (("dbf", 32), ("fp", "wrongfp000001")):
            row = dict(base, **{field: value})
            with self.subTest(field=field):
                text, reason = generate.render_engine_card(row, facts)
                self.assertIsNone(text)
                self.assertTrue(reason)

    def test_main_skips_id_already_registered_under_another_filename(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "engine").mkdir()
            (root / "tests").mkdir()
            registered = root / generate.ENGINE_DIR / "OldName.cs"
            registered.parent.mkdir(parents=True)
            registered.write_text('[LeagueCard("CARD_A", 31)]\n', encoding="utf-8")
            write_json(root / "facts/league/wild.json", {"overlay": {"cards": [
                {"id": "CARD_A", "dbf": 31, "fp": "factsfp000001"}]}})
            write_json(root / "facts/league/source/cards.en.json", [{"id": "CARD_A", "type": "MINION"}])
            spec = root / "spec.tsv"
            spec.write_text("CARD_A\t31\tfactsfp000001\tminion-keywords\tkeywords=none\n", encoding="utf-8")
            self.assertEqual(generate.main(["--spec", str(spec), "--out-root", str(root)]), 0)
            self.assertFalse((root / generate.ENGINE_DIR / "CARD_A.cs").exists())
            self.assertFalse((root / generate.PROOF_DIR / "CARD_A.cs").exists())


    def test_audit_reports_old_power_and_new_registration_without_fingerprint(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            p = seed_facts(root)
            for key in ("en", "zh"):
                write_json(p[key], [{"id": "BASE_B", "dbfId": 12, "cost": 2}])
            p["sets"].mkdir(parents=True)
            (p["sets"] / "TgtCardsGen.cs").write_text('cards.Add("BASE_B", new CardDef());')
            (p["sets"] / "Other.cs").write_text('[LeagueCard("BASE_B", 12, StandardModule = true, UsesLegacy = true)]')
            with contextlib.redirect_stdout(io.StringIO()) as out:
                self.assertEqual(carddb.audit(p, ["BASE_B"]), 1)
            for term in ("cost=0->2", "multiple-sites", "TgtCardsGen.cs:1", "Other.cs:1 [standard+CardDef]"):
                self.assertIn(term, out.getvalue())

    def test_skeleton_uses_public_base_row_and_stays_unimplemented(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            seed_facts(root)
            facts = generate.load_facts(root)
            facts["zh"]["BASE_B"] = facts["en"]["BASE_B"] = {"name": "Card", "type": "MINION"}
            engine, proofs = root / generate.ENGINE_DIR, root / generate.PROOF_DIR
            engine.mkdir(parents=True)
            proofs.mkdir(parents=True)
            with patch.multiple(skeleton, ROOT=root, ENGINE_DIR=engine, PROOF_DIR=proofs):
                skeleton.skeleton("BASE_B", False, facts=facts, sites={})
            text = (engine / "BASE_B.cs").read_text()
            self.assertIn('[LeagueCard("BASE_B", 12)]', text)
            self.assertIn("card.Implemented = false;", text)
            self.assertIn("private static void Numbers()", (proofs / "BASE_B.cs").read_text())

    def test_spell_extraction_rejects_partial_matches(self):
        extract = generate.extract_text_params
        self.assertEqual(extract("Deal $2 damage to a minion.", "spell-deal-damage"),
                         {"damage": "2", "target": "minion", "spell_damage": "1"})
        self.assertEqual(extract("Deal $2 damage to a minion. Draw a card.", "spell-deal-damage"), {})

    def test_namespaced_registration_outside_league(self):
        with tempfile.TemporaryDirectory() as tmp:
            p = carddb.paths(Path(tmp))
            path = p["sets"] / "Client/Sets/CORE/Reprint.cs"
            path.parent.mkdir(parents=True)
            path.write_text('[A.B.LeagueCard("OLD", 42, Version = "abc")]\n[StandardCard("CORE_OLD", 43)]')
            self.assertEqual(carddb.read_pins(p["sets"]), {"OLD": [(path, "abc")]})
            self.assertIn("OLD", carddb.registration_sites(p["sets"]))


    def test_single_card_sources_share_one_owner(self):
        sets = carddb.paths(ROOT)["sets"]
        league = sets / "Client/Sets/League"
        pins = carddb.read_pins(sets)
        self.assertTrue(pins)
        for cid, rows in pins.items():
            self.assertEqual([path for path, _ in rows], [league / (cid + ".cs")])
        legacy = {}
        for path in sets.rglob("*.cs"):
            code = carddb.COMMENT.sub("", path.read_text(encoding="utf-8-sig"))
            for cid in pool_audit.CARDS_ADD.findall(code):
                self.assertNotIn(cid, legacy)
                legacy[cid] = path
                owner = league if cid in pins else sets / "Legacy"
                self.assertEqual(path, owner / (cid + ".cs"))
        self.assertTrue(legacy)

    def test_league_registration_ids_remain_visible_to_carddb(self):
        sets = carddb.paths(ROOT)["sets"]
        for path in sets.rglob("*.cs"):
            code = carddb.COMMENT.sub("", path.read_text(encoding="utf-8-sig"))
            self.assertEqual(code.count("LeagueCard("), len(carddb.PIN.findall(code)), path.name)


if __name__ == "__main__":
    unittest.main()
