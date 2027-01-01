"""tools/league/cardgen/generate.py 的单测：spec 解析、文本抽取、模板渲染形状、覆盖拒绝。"""
import tempfile
import unittest
from pathlib import Path

import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from league.cardgen import generate  # noqa: E402

EMPTY_FACTS = {"wild": {}, "base": {}, "en": {}, "zh": {}}


def spec_row(cid="REV_000", dbf=123, fp="abc123def456", template="battlecry-deal-damage", params="damage=4"):
    return {"id": cid, "dbf": dbf, "fp": fp, "template": template, "params": generate.parse_params(params)}


class TestParseSpec(unittest.TestCase):
    def test_parses_rows_and_skips_comments(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "spec.tsv"
            path.write_text(
                "# 注释行\n"
                "\n"
                "REV_000\t123\tabc123def456\tbattlecry-deal-damage\tdamage=4;pool=enemy\n"
                "GDB_331\t112029\t\tpool-not-a-template\t\n",
                encoding="utf-8")
            rows = generate.parse_spec(path)
            self.assertEqual(len(rows), 2)
            self.assertEqual(rows[0]["id"], "REV_000")
            self.assertEqual(rows[0]["dbf"], 123)
            self.assertEqual(rows[0]["params"], {"damage": "4", "pool": "enemy"})
            self.assertEqual(rows[1]["template"], "pool-not-a-template")

    def test_bad_field_count_raises(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "spec.tsv"
            path.write_text("REV_000\t123\tabc\ttemplate\n", encoding="utf-8")
            with self.assertRaises(ValueError):
                generate.parse_spec(path)

    def test_parse_params_empty_and_pairs(self):
        self.assertEqual(generate.parse_params(""), {})
        self.assertEqual(generate.parse_params("a=1"), {"a": "1"})
        self.assertEqual(generate.parse_params("a=1;b=2;c="), {"a": "1", "b": "2", "c": ""})


class TestExtractTextParams(unittest.TestCase):
    def test_deal_damage_random_enemy(self):
        got = generate.extract_text_params("Deathrattle: Deal 8 damage to a random enemy.", "deathrattle-deal-damage")
        self.assertEqual(got, {"damage": "8", "pool": "enemy"})

    def test_deal_damage_dollar_and_minion_pool(self):
        got = generate.extract_text_params("Battlecry: Deal $2 damage to a random enemy minion.", "battlecry-deal-damage")
        self.assertEqual(got, {"damage": "2", "pool": "enemy_minion"})

    def test_draw_n(self):
        self.assertEqual(generate.extract_text_params("Battlecry: Draw 2 cards.", "battlecry-draw-n"), {"count": "2"})

    def test_buff(self):
        got = generate.extract_text_params("Battlecry: Give your minions +2/+3.", "battlecry-buff")
        self.assertEqual(got, {"attack": "2", "health": "3"})

    def test_keywords_only_real_keywords(self):
        got = generate.extract_text_params("Taunt\nBattlecry: Deal 2 damage.", "minion-keywords")
        self.assertEqual(got, {})
        got = generate.extract_text_params("<b>Taunt</b>, <b>Divine Shield</b>", "minion-keywords")
        self.assertEqual(got, {"keywords": "taunt,divine_shield"})

    def test_unextractable_returns_empty(self):
        self.assertEqual(generate.extract_text_params("Battlecry: If you hold a Frost spell, gain 5 Armor.", "battlecry-buff"), {})


class TestRenderTemplates(unittest.TestCase):
    """每个模板的任务树形状：与引擎里读过的真实单卡文件同形。"""

    def facts_for(self, text="Deathrattle: Deal 4 damage to a random enemy.", ctype="MINION"):
        cid = "REV_000"
        tags = {48: 3, 47: 2, 45: 4}
        for marker, tag in (("Battlecry:", 218), ("Deathrattle:", 217), ("Taunt", 190), ("Divine Shield", 194)):
            if marker in text:
                tags[tag] = 1
        return {
            "wild": {cid: {"id": cid, "fp": "abc123def456", "dbf": 123, "tags": tags},
                     "REV_000e": {"dbf": 777, "fp": "enchant123"}},
            "base": {"REV_000t": {"dbf": 999, "tags": {47: 2, 45: 1}}},
            "en": {cid: {"id": cid, "name": "Test Owl", "text": text, "type": ctype, "collectible": True},
                   "REV_000t": {"name": "Owl", "type": "MINION"},
                   "REV_000e": {"name": "Blessing", "type": "ENCHANTMENT", "text": "+2/+3."}},
            "zh": {cid: {"id": cid, "text": "亡语：随机对一个敌人造成4点伤害。", "type": "MINION", "cardClass": "neutral", "rarity": "common"}},
        }

    def render(self, template, params, facts=None):
        return generate.render_engine_card(spec_row(template=template, params=params), facts or self.facts_for())

    def test_deathrattle_deal_damage_shape(self):
        text, notes = self.render("deathrattle-deal-damage", "damage=4;pool=enemy")
        self.assertEqual(notes, [])
        self.assertIn('[LeagueCard("REV_000", 123, Version = "abc123def456")]', text)
        self.assertIn("DeathrattleTask = ComplexTask.Create(", text)
        self.assertIn("new RandomTask(1, EntityType.ENEMIES)", text)
        self.assertIn("new DamageTask(4, EntityType.STACK))", text)
        self.assertIn("namespace SabberStoneCore.CardSets.Client.Sets.League", text)
        self.assertNotIn("TODO(需人工): verify the token", text)

    def test_battlecry_deal_damage_pool_enemy_minion(self):
        facts = self.facts_for("Battlecry: Deal 1 damage to a random enemy minion.")
        text, _ = self.render("battlecry-deal-damage", "damage=1;pool=enemy_minion", facts)
        self.assertIn("PowerTask = ComplexTask.Create(", text)
        self.assertIn("new RandomTask(1, EntityType.OP_MINIONS)", text)

    def test_deathrattle_summon_shape(self):
        facts = self.facts_for("Deathrattle: Summon two 2/1 Owls.")
        row = spec_row(template="deathrattle-summon", params="token=REV_000t;count=2;token_dbf=999")
        files, _ = generate.plan_card_files(row, facts)
        text = files[generate.ENGINE_DIR / "REV_000.cs"]
        self.assertIn("DeathrattleTask = ComplexTask.Conditional(", text)
        self.assertIn('new SummonTask("REV_000t", 2, SummonSide.DEATHRATTLE))', text)
        self.assertIn('!p.Controller.BoardZone.IsFull', text)
        self.assertNotIn('[LeagueCard("REV_000t"', text)
        self.assertIn('[LeagueCard("REV_000t", 999)]', files[generate.ENGINE_DIR / "REV_000t.cs"])

    def test_battlecry_summon_shape(self):
        facts = self.facts_for("Battlecry: Summon an Owl.")
        facts["wild"]["REV_000t"] = dict(facts["base"].pop("REV_000t"), fp="tok123")
        row = spec_row(template="battlecry-summon-n", params="token=REV_000t;count=1;token_dbf=999;token_fp=tok123")
        files, _ = generate.plan_card_files(row, facts)
        text = files[generate.ENGINE_DIR / "REV_000.cs"]
        self.assertIn("PowerTask = ComplexTask.Conditional(", text)
        self.assertIn('new SummonTask("REV_000t", 1, SummonSide.DEFAULT))', text)
        self.assertNotIn('[LeagueCard("REV_000t"', text)
        self.assertIn('[LeagueCard("REV_000t", 999, Version = "tok123")]', files[generate.ENGINE_DIR / "REV_000t.cs"])

    def test_battlecry_draw_shape(self):
        text, _ = self.render("battlecry-draw-n", "count=2", self.facts_for("Battlecry: Draw 2 cards."))
        self.assertIn("PowerTask = new DrawTask(2) };", text)

    def test_battlecry_buff_shape(self):
        facts = self.facts_for("Battlecry: Give your minions +2/+3.")
        row = spec_row(template="battlecry-buff", params="attack=2;health=3;enchant=REV_000e;enchant_dbf=777")
        files, _ = generate.plan_card_files(row, facts)
        text = files[generate.ENGINE_DIR / "REV_000.cs"]
        enchant = files[generate.ENGINE_DIR / "REV_000e.cs"]
        self.assertIn('new AddEnchantmentTask("REV_000e", EntityType.MINIONS)', text)
        self.assertNotIn('[LeagueCard("REV_000e"', text)
        self.assertIn("new Enchant(Effects.Attack_N(2), Effects.Health_N(3))", enchant)
        self.assertIn('[LeagueCard("REV_000e", 777, Version = "enchant123")]', enchant)

    def test_spell_deal_damage_shape(self):
        facts = self.facts_for("Deal $5 damage.", "SPELL")
        text, _ = self.render("spell-deal-damage", "damage=5;spell_damage=1;target=any", facts)
        self.assertIn("new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } }", text)
        self.assertIn("new DamageTask(5, EntityType.TARGET, true)", text)

    def test_spell_deal_damage_minion_target(self):
        facts = self.facts_for("Deal #5 damage to a minion.", "SPELL")
        text, _ = self.render("spell-deal-damage", "damage=5;target=minion", facts)
        self.assertIn("{ PlayReq.REQ_MINION_TARGET, 0 }", text)
        self.assertIn("new DamageTask(5, EntityType.TARGET)", text)

    def test_tag_only_minions_use_base_object_and_real_play(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "facts").mkdir()
            (root / "facts/violet-hold-2026-09.json").write_text('{"cards":[{"id":"REV_000","dbf":123}]}')
            self.assertEqual(generate.load_facts(root)["base"]["REV_000"]["dbf"], 123)
        facts = self.facts_for()
        text, error = self.render("minion-keywords", "keywords=none", facts)
        self.assertIsNone(text)
        self.assertIn("card text", error)
        facts = self.facts_for("")
        text, _ = self.render("minion-keywords", "keywords=none", facts)
        self.assertIn("card.Implemented = true", text)
        proof = generate.render_proof(spec_row(template="minion-keywords", params="keywords=none"), facts)
        self.assertIn("MechanicProof.Play(", proof)
        self.assertNotIn("TODO", proof)

    def test_minion_keywords_shape(self):
        facts = self.facts_for("Taunt, Divine Shield")
        text, _ = self.render("minion-keywords", "keywords=taunt,divine_shield", facts)
        self.assertIn("card.Implemented = true;", text)
        self.assertNotIn("new Power", text)
        self.assertNotIn("PowerTask", text)


class TestProofSkeleton(unittest.TestCase):
    def test_numbers_prefilled_and_behavior_asserted(self):
        facts = TestRenderTemplates().facts_for()
        text = generate.render_proof(spec_row(template="deathrattle-deal-damage", params="damage=4"), facts)
        self.assertIn('[GroupProof("card-REV_000")]', text)
        self.assertIn('MechanicProof.Registered(Id);', text)
        self.assertIn("card.Type == CardType.MINION && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 4", text)
        self.assertIn("card[GameTag.DEATHRATTLE] == 1", text)
        self.assertIn("MechanicProof.Damage(game, body, body.Health);", text)
        self.assertIn("Check(target.Damage == 4", text)
        self.assertNotIn("TODO", text)
        self.assertIn("private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);", text)

    def test_proof_rejects_missing_facts(self):
        with self.assertRaisesRegex(ValueError, "no definition"):
            generate.render_proof(spec_row(), EMPTY_FACTS)


class TestSkipAndIdempotence(unittest.TestCase):
    def test_refuses_without_out_root(self):
        with tempfile.TemporaryDirectory() as tmp:
            spec = Path(tmp) / "spec.tsv"
            spec.write_text("REV_000\t123\tabc\tminion-keywords\tkeywords=taunt\n", encoding="utf-8")
            rc = generate.main(["--spec", str(spec), "--out-root", str(Path(tmp) / "not-a-repo")])
            self.assertEqual(rc, 2)

    def test_existing_files_are_skipped_not_overwritten(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            engine = root / generate.ENGINE_DIR / "REV_000.cs"
            proof = root / generate.PROOF_DIR / "REV_000.cs"
            engine.parent.mkdir(parents=True)
            proof.parent.mkdir(parents=True)
            engine.write_text("// existing", encoding="utf-8")
            proof.write_text("// existing", encoding="utf-8")
            spec = root / "spec.tsv"
            spec.write_text("REV_000\t123\tabc\tminion-keywords\tkeywords=taunt\n", encoding="utf-8")
            rc = generate.main(["--spec", str(spec), "--out-root", str(root)])
            self.assertEqual(rc, 0)
            self.assertEqual(engine.read_text(encoding="utf-8"), "// existing")
            self.assertEqual(proof.read_text(encoding="utf-8"), "// existing")

    def test_unknown_template_skips_with_reason(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "engine").mkdir()
            (root / "tests").mkdir()
            spec = root / "spec.tsv"
            spec.write_text("REV_000\t123\tabc\tbattlecry-discover\t\n", encoding="utf-8")
            rc = generate.main(["--spec", str(spec), "--out-root", str(root)])
            self.assertEqual(rc, 0)
            self.assertFalse((root / generate.ENGINE_DIR / "REV_000.cs").exists())

    def test_missing_definition_row_skips(self):
        # wild.json 和基础卡文件里都没有 → 先进池再生成（skeleton.py 同一口径）。
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "engine").mkdir()
            (root / "tests").mkdir()
            spec = root / "spec.tsv"
            spec.write_text("REV_000\t123\tabc\tminion-keywords\tkeywords=taunt\n", encoding="utf-8")
            rc = generate.main(["--spec", str(spec), "--out-root", str(root)])
            self.assertEqual(rc, 0)
            self.assertFalse((root / generate.ENGINE_DIR / "REV_000.cs").exists())

    def test_writes_when_row_in_base_file(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "engine").mkdir()
            (root / "tests").mkdir()
            (root / "facts").mkdir()
            (root / "facts/violet-hold-2026-09.json").write_text(
                '[{"id": "REV_000", "dbfId": 123, "tags": [[190, 1], [202, 4], [45, 1]]}]', encoding="utf-8")
            source = root / "facts/league/source/cards.en.json"
            source.parent.mkdir(parents=True)
            source.write_text('[{"id": "REV_000", "type": "MINION", "text": "Taunt"}]', encoding="utf-8")
            spec = root / "spec.tsv"
            spec.write_text("REV_000\t123\t\tminion-keywords\tkeywords=taunt\n", encoding="utf-8")
            rc = generate.main(["--spec", str(spec), "--out-root", str(root)])
            self.assertEqual(rc, 0)
            engine = (root / generate.ENGINE_DIR / "REV_000.cs").read_text(encoding="utf-8")
            self.assertIn('[LeagueCard("REV_000", 123)]', engine)  # 基础行卡：不带 Version
            self.assertNotIn("Version =", engine)


if __name__ == "__main__":
    unittest.main()
