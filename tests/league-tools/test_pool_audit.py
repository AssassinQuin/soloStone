"""卡池普查：武器耐久按 tag 187 比、行注释里的属性示例不算登记、标准与狂野口径、数值不符只数对不上的行。

合成的小仓库：源表 5 张卡（含 1 张皮肤、1 张不可收集的衍生卡）、基文件外层 2 行加 overlay 1 行、wild.json 1 行、
实现表 5 行（含 1 张源表没有的卡），引擎源码树里放一个 CardsGen、两个登记文件和一个辅助文件。
proof 覆盖按三条件（可收集、在实现表、已实现）候选卡分专属文件/别处提及/两者皆无三档，缺 dump 不出该行。
"""
import contextlib
import io
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import pool_audit as pa  # noqa: E402

from league_case import LeagueCase  # noqa: E402


def _write(path: Path, data) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")


def _source(card: str, set_: str, collectible: bool = True, **numbers) -> dict:
    return {"id": card, "set": set_, "collectible": collectible, "type": "MINION", **numbers}


class PoolAuditFixture:
    def _repo(self) -> Path:
        root = self.tmp_path
        _write(root / pa.SOURCE, [
            _source("S1", "NEW", cost=2, attack=1, health=4),
            _source("S2", "NEW", cost=4, attack=1, health=3),
            _source("S3", "OLD", cost=3, attack=2, health=2),
            _source("S4", "HERO_SKINS", cost=1, attack=1, health=1),
            _source("T1", "OLD", collectible=False),
        ])
        _write(root / pa.BASE, {"cards": [
            {"id": "S2", "tags": [[47, 1], [48, 4], [187, 3]]},
            {"id": "S3", "tags": [[45, 2], [47, 2], [48, 9]]},
        ], "overlay": {"cards": [{"id": "T1", "tags": [[48, 0]]}]}})
        _write(root / pa.WILD, {"cards": [], "overlay": {"cards": [{"id": "S1", "tags": [[45, 4], [47, 1], [48, 2]]}]}})
        _write(root / pa.SETS, {"years": [{"name": "Y", "sets": [{"id": 1, "code": "NEW"}]}], "core": {"id": 2, "code": "CORE"}})
        _write(root / "data/league/unused.json", {"code": "DECOY"})
        return root

    def _dump(self, root: Path) -> Path:
        path = root / "dump.tsv"
        rows = [("S1", "1", "NEW", "MINION", "1"), ("S2", "1", "NEW", "WEAPON", "1"), ("S3", "0", "OLD", "MINION", "1"),
                ("T1", "0", "OLD", "MINION", "0"), ("X9", "1", "OLD", "MINION", "0")]
        path.write_text("id\timplemented\tset\ttype\tcollectible\n" + "".join("\t".join(row) + "\n" for row in rows), encoding="utf-8")
        return path

    def _sources(self, root: Path) -> None:
        files = {
            "CardSets/TgtCardsGen.cs": 'cards.Add("S1", new CardDef(new Power()));\ncards.Add("G2", new CardDef());\n',
            "CardSets/Client/Sets/League/S1.cs": '// 示例：[LeagueCard("ID", dbfId)]\n[LeagueCard(\n    "S1", 11,\n    Version = "ab")]\n',
            "CardSets/Client/Sets/League/Two.cs": '[LeagueCard("A_1", 1)]\n[LeagueCard("A_2", 2, Version = "x")]\n',
            "CardSets/Client/Sets/League/Helper.cs": "internal static class Helper { }\n",
            "CardSets/Client/Sets/X/Y.cs": '[StandardCard("S2", 12)]\n[StandardCard("G2", 13)]\n',
        }
        for name, text in files.items():
            path = root / pa.CARD_SRC / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text, encoding="utf-8")


class PoolAuditTest(PoolAuditFixture, LeagueCase):
    def test_weapon_durability_compares_against_the_health_field(self):
        self.assertEqual(pa.engine_numbers({"tags": [[47, 1], [48, 4], [187, 3]]}), (4, 1, 3))
        self.assertEqual(pa.engine_numbers({"tags": [[45, 2], [47, 2], [48, 9]]}), (9, 2, 2))
        self.assertEqual(pa.engine_numbers({"tags": [[48, 0]]}), (0, 0, 0))

    def test_attribute_arguments_span_lines_and_skip_comment_examples(self):
        text = '// [LeagueCard("ID", dbfId)]\n[LeagueCard(\n "S1", 11,\n Version = "ab")]\n[StandardCard("A(b)", 1)]\n'
        self.assertEqual(pa.attribute_args(text, "LeagueCard"), ['\n "S1", 11,\n Version = "ab"'])
        self.assertEqual(pa.attribute_args(text, "StandardCard"), ['"A(b)", 1'])

    def test_standard_codes_come_from_the_rotation_file_only(self):
        root = self._repo()
        self.assertEqual(pa.standard_codes(root / pa.SETS), {"NEW", "CORE"})

    def test_files_and_registration_without_a_dump(self):
        root = self._repo()
        self._sources(root)
        report = pa.audit(root)
        self.assertEqual((report["source_rows"], report["source_collectible"], report["source_sets"]), (5, 4, 3))
        self.assertEqual((report["base_ids"], report["wild_ids"], report["base_wild_overlap"]), (3, 1, 0))
        self.assertEqual((report["base_number_mismatch_collectible"], report["base_number_mismatch_all"]), (1, 1))
        self.assertEqual(report["wild_number_mismatch_all"], 0)
        self.assertNotIn("table", report)
        self.assertNotIn("proof", report)
        self.assertEqual([line.split()[0] for line in pa._lines(report)],
                         ["source", "files", "channels", "league_dir", "table:"])
        self.assertEqual(report["registration"], {
            "cardsgen_files": 1, "cardsgen_ids": 2, "standardcard_ids": 2, "standardcard_fingerprinted": 0,
            "leaguecard_ids": 3, "leaguecard_fingerprinted": 2, "league_and_cardsgen": 1, "standard_and_cardsgen": 1,
            "league_and_standard": 0, "league_dir_files": 3, "league_dir_with_attribute": 2, "league_dir_multi_card": 1,
            "league_dir_helper": 1, "league_dir_not_named_by_own_id": 1})

    def test_migrated_leaguecard_routes_standard_module_to_standard_channel(self):
        root = self._repo()
        path = root / pa.CARD_SRC / "CardSets/Client/Sets/League/S1.cs"
        path.parent.mkdir(parents=True, exist_ok=True)
        (root / pa.CARD_SRC / "CardSets/TgtCardsGen.cs").write_text(
            'cards.Add("S1", new CardDef());\ncards.Add("S2", new CardDef());\n', encoding="utf-8")
        path.write_text(
            '[SabberStoneCore.CardSets.Client.Sets.League.LeagueCard("S1", 11, UsesLegacy = true, Version = "std-fp", StandardModule = true)]\n'
            '[LeagueCard("S2", 12, StandardModule = false, Version = "wild-fp", UsesLegacy = true)]\n',
            encoding="utf-8")
        report = pa.audit(root)["registration"]
        self.assertEqual((report["standardcard_ids"], report["standardcard_fingerprinted"]), (1, 1))
        self.assertEqual((report["leaguecard_ids"], report["leaguecard_fingerprinted"]), (1, 1))
        self.assertEqual((report["standard_and_cardsgen"], report["league_and_cardsgen"],
                          report["league_and_standard"]), (1, 1, 0))

    def test_pools_with_a_dump(self):
        root = self._repo()
        report = pa.audit(root, self._dump(root))
        self.assertEqual(report["table"], {"cards": 5, "implemented": 3, "ids_not_in_source": 1})
        self.assertEqual(report["standard"], {"total": 2, "in_table": 2, "implemented": 2})
        self.assertEqual(report["wild"]["total"], 3)
        self.assertEqual((report["wild"]["in_table"], report["wild"]["implemented"]), (3, 2))
        self.assertEqual(report["wild"]["missing_by_set"], [])
        self.assertEqual(report["wild"]["unimplemented_in_table_by_set"], [("OLD", 1)])

    def test_proof_coverage_sorts_candidates_into_three_tiers(self):
        root = self._repo()
        source = root / pa.SOURCE
        rows = json.loads(source.read_text(encoding="utf-8")) + [_source("S5", "OLD")]
        _write(source, rows)
        dump = self._dump(root)
        dump.write_text(dump.read_text(encoding="utf-8") + "S5\t1\tOLD\tMINION\t1\n", encoding="utf-8")
        cards = root / "tests/league/Cards"
        cards.mkdir(parents=True)
        (cards / "S1.cs").write_text('cards.Add("S1"); // 专属文件自己提及 id，仍归专属档\n', encoding="utf-8")
        (cards / "S9.cs").write_text('cards.Add("X9"); // 候选之外的 id 与文件名不进档\n', encoding="utf-8")
        (root / "tests/league/Pools.cs").write_text('Assert.Contains("S2", ids); // 无专属文件，只被别处提及\n', encoding="utf-8")
        report = pa.audit(root, dump)
        self.assertEqual(report["proof"], {"dedicated": 1, "mentioned": 1, "unmentioned": 1})
        self.assertIn("proof dedicated=1 mentioned=1 unmentioned=1", "\n".join(pa._lines(report)))

    def test_missing_and_unimplemented_are_ranked_by_set(self):
        root = self._repo()
        source = root / pa.SOURCE
        rows = json.loads(source.read_text(encoding="utf-8"))
        rows += [_source(f"M{i}", "BIG" if i < 2 else "SMALL") for i in range(3)]
        _write(source, rows)
        report = pa.audit(root, self._dump(root))
        self.assertEqual(report["wild"]["total"], 6)
        self.assertEqual(report["wild"]["missing_by_set"], [("BIG", 2), ("SMALL", 1)])

    def test_main_prints_one_line_per_topic(self):
        root = self._repo()
        self._sources(root)
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = pa.main(["--root", str(root), "--dump", str(self._dump(root))])
        self.assertEqual(code, 0)
        self.assertEqual([line.split()[0] for line in out.getvalue().splitlines()],
                         ["source", "files", "channels", "league_dir", "proof", "table", "standard", "wild"])
        self.assertIn("base_number_mismatch_collectible=1", out.getvalue())
        self.assertIn("proof dedicated=0 mentioned=0 unmentioned=2", out.getvalue())

    def test_json_dump_holds_the_same_numbers(self):
        root = self._repo()
        self._sources(root)
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            pa.main(["--root", str(root), "--json"])
        report = json.loads(out.getvalue())
        self.assertEqual((report["base_number_mismatch_all"], report["registration"]["cardsgen_ids"]), (1, 2))
