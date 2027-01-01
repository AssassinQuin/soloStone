"""生成器按整组校验、每张牌独立写入的回归测试。"""
import contextlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league.cardgen import generate  # noqa: E402


class SingleCardGenerationTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        (self.root / "engine").mkdir()
        (self.root / "tests").mkdir()
        self.engine = self.root / generate.ENGINE_DIR
        self.proofs = self.root / generate.PROOF_DIR
        self.definition = [
            {"id": "TEST_001", "dbf": 123, "fp": "sumold", "behaviorFp": "sum123",
             "tags": [[202, 4], [217, 1], [47, 3], [45, 1], [48, 2]]},
            {"id": "TEST_001t", "dbf": 124, "fp": "owlold", "behaviorFp": "owl124",
             "tags": [[202, 4], [47, 2], [45, 1], [48, 1]]},
            {"id": "TEST_002", "dbf": 125, "fp": "buff125",
             "tags": [[202, 4], [218, 1], [47, 3], [45, 2], [48, 2]]},
            {"id": "TEST_002e", "dbf": 126, "fp": "stat126", "tags": [[202, 6]]},
        ]
        self.source = [
            {"id": "TEST_001", "type": "MINION", "name": "Summoner",
             "text": "Deathrattle: Summon two 2/1 Owls.", "mechanics": ["DEATHRATTLE"]},
            {"id": "TEST_001t", "type": "MINION", "name": "Owl"},
            {"id": "TEST_002", "type": "MINION", "name": "Giver",
             "text": "Battlecry: Give your minions +2/+3.", "mechanics": ["BATTLECRY"]},
            {"id": "TEST_002e", "type": "ENCHANTMENT", "name": "Blessing", "text": "+2/+3."},
        ]
        self.save_facts()

    def write(self, path, text):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def save_facts(self):
        self.write(self.root / "facts/league/wild.json", json.dumps({"cards": self.definition}))
        self.write(self.root / "facts/league/source/cards.en.json", json.dumps(self.source))

    def generate(self, spec="TEST_001\t0\t\tdeathrattle-summon\ttoken=TEST_001t"):
        path = self.root / "spec.tsv"
        self.write(path, spec + "\n")
        with contextlib.redirect_stdout(io.StringIO()) as out, contextlib.redirect_stderr(io.StringIO()) as errors:
            code = generate.main(["--out-root", str(self.root), "--spec", str(path)])
        return code, out.getvalue() + errors.getvalue()

    def assert_no_card_files(self):
        self.assertEqual(list(self.engine.glob("TEST*.cs")), [])
        self.assertEqual(list(self.proofs.glob("TEST*.cs")), [])

    def test_token_gets_distinct_engine_and_behavior_proof(self):
        self.assertEqual(self.generate()[0], 0)
        self.assertEqual({path.stem for path in self.engine.glob("*.cs")}, {"TEST_001", "TEST_001t"})
        self.assertEqual({path.stem for path in self.proofs.glob("*.cs")}, {"TEST_001", "TEST_001t"})
        for cid, dbf, pin in (("TEST_001", 123, "sum123"), ("TEST_001t", 124, "owl124")):
            engine = (self.engine / f"{cid}.cs").read_text()
            proof = (self.proofs / f"{cid}.cs").read_text()
            self.assertEqual(engine.count("[LeagueCard("), 1)
            self.assertIn(f'[LeagueCard("{cid}", {dbf}, Version = "{pin}")]', engine)
            self.assertIn(f'[GroupProof("card-{cid}")]', proof)
            self.assertNotIn("TODO", proof)
        self.assertIn('m.Card.Id == "TEST_001t"', (self.proofs / "TEST_001.cs").read_text())
        self.assertIn("LeagueCardsProof.Summon(p, Id)", (self.proofs / "TEST_001t.cs").read_text())

    def test_enchant_gets_distinct_engine_and_behavior_proof(self):
        self.assertEqual(self.generate("TEST_002\t0\t\tbattlecry-buff\tenchant=TEST_002e")[0], 0)
        engine = (self.engine / "TEST_002e.cs").read_text()
        proof = (self.proofs / "TEST_002e.cs").read_text()
        self.assertIn('[LeagueCard("TEST_002e", 126, Version = "stat126")]', engine)
        self.assertIn("Effects.Health_N(3)", engine)
        self.assertIn('[GroupProof("card-TEST_002e")]', proof)
        self.assertIn("AppliedEnchantments?.Any(e => e.Card.Id == Id)", proof)
        self.assertIn("body.AttackDamage == attack + 2 && body.Health == health + 3", proof)
        self.assertNotIn("TODO", proof)

    def test_renamed_registration_and_proof_block_the_entire_group(self):
        cases = (
            (self.engine / "Other.cs", '[LeagueCard("TEST_001t", 124)]', "duplicate registration"),
            (self.proofs / "Other.cs", '[GroupProof("other", "card-TEST_001t")]', "duplicate proof"),
        )
        for path, content, reason in cases:
            with self.subTest(path=path):
                self.write(path, content)
                code, result = self.generate()
                self.assertEqual(code, 0)
                self.assertIn(reason, result)
                self.assertEqual(path.read_text(), content)
                self.assert_no_card_files()
                path.unlink()

    def test_existing_aux_proof_leaves_all_other_files_untouched(self):
        proof = self.proofs / "TEST_001t.cs"
        self.write(proof, "// prior proof")
        code, result = self.generate()
        self.assertEqual(code, 0)
        self.assertIn("already exists", result)
        self.assertEqual(proof.read_text(), "// prior proof")
        self.assertFalse((self.proofs / "TEST_001.cs").exists())
        self.assertEqual(list(self.engine.glob("*.cs")), [])

    def test_invalid_input_never_writes_any_files(self):
        for params in (
            "token=../TEST_001t", 'token=TEST_001t")', "token=TEST_001",
            "token=TEST_001t;token_dbf=125", "token=TEST_001t;token_fp=owlold",
            "token=TEST_001t;count=2147483648", "token=TEST_001t;count=0",
            "token=TEST_001t;count=２", "token=TEST_001t;count=2+1",
            "token=TEST_001t;count=1", "token=TEST_001t;token_stats=3/1",
            "token=TEST_001t;count=2;count=2",
        ):
            with self.subTest(params=params):
                _, result = self.generate(f"TEST_001\t0\t\tdeathrattle-summon\t{params}")
                self.assertTrue("skip" in result or "refusing" in result, result)
                self.assert_no_card_files()

    def test_unsupported_card_text_cannot_be_overridden_with_explicit_params(self):
        for card_text in (
            "Deathrattle: Summon two 2/1 Owls. Draw a card.",
            "Battlecry: Summon two 2/1 Owls.",
            "Deathrattle: Summon two 2/1 Owls with Rush.",
            "Deathrattle: Summon two 2/1 Dragons.",
            "Deathrattle: Summon two 3/1 Owls.",
        ):
            with self.subTest(card_text=card_text):
                self.source[0]["text"] = card_text
                self.save_facts()
                _, result = self.generate("TEST_001\t0\t\tdeathrattle-summon\ttoken=TEST_001t;count=2")
                self.assertIn("skip TEST_001", result)
                self.assert_no_card_files()

    def test_rejects_wrong_token_type_and_active_token(self):
        for source in ({"type": "SPELL"}, {"text": "Draw a card."}):
            with self.subTest(source=source):
                original = self.source[1]
                self.source[1] = dict(original, **source)
                self.save_facts()
                self.assertIn("skip TEST_001", self.generate()[1])
                self.assert_no_card_files()
                self.source[1] = original

    def test_exclusive_creation_rolls_back_earlier_files(self):
        first, existing = Path("new.cs"), Path("existing.cs")
        self.write(self.root / existing, "prior")
        with self.assertRaises(FileExistsError):
            generate.write_card_files(self.root, {first: "new", existing: "replacement"})
        self.assertFalse((self.root / first).exists())
        self.assertEqual((self.root / existing).read_text(), "prior")


if __name__ == "__main__":
    unittest.main()
