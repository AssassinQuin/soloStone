"""卡牌数据库(tools/league/carddb.py): 版本指纹、两次卡表之间的差量、更新一次留一份、对不上的指纹、换指纹。"""
import contextlib
import io
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from league import carddb  # noqa: E402
from league.carddb import (by_id, bump, card_version, fact_versions, http_date, make_delta,  # noqa: E402
                           net_changes, read_index, read_pins, stale, write_delta, write_index)
from league.cards import URL, URL_EN, dump_cards, slim_cards  # noqa: E402

from league_case import LeagueCase  # noqa: E402

UPSTREAM = "Thu, 10 Dec 2026 19:38:50 GMT"


def card(cid, **fields):
    base = {"id": cid, "dbfId": 1, "name": cid, "type": "MINION", "set": "TGT", "collectible": True,
            "cost": 1, "attack": 1, "health": 1}
    base.update(fields)
    return base


def pack(cards, updated=UPSTREAM):
    slim = slim_cards(cards)
    return slim, dump_cards(slim), updated


def facts(path: Path, rows: list) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({"schemaVersion": 1, "meta": "league-wild", "cards": [],
                                "overlay": {"schemaVersion": 1, "cards": rows}}), encoding="utf-8")


class VersionTests(LeagueCase):
    def test_only_printed_numbers_leave_behavior_pin_unchanged(self):
        original = card("A_001")
        baseline = carddb.fingerprints(original)
        for key in ("cost", "attack", "health", "armor"):
            updated = carddb.fingerprints({**original, key: 4})
            self.assertNotEqual(updated["fp"], baseline["fp"])
            self.assertNotEqual(updated["statsFp"], baseline["statsFp"])
            self.assertEqual(updated["behaviorFp"], baseline["behaviorFp"])
        for change in ({"overload": 2}, {"text": "造成2点伤害。"}, {"spellDamage": 1}, {"mechanics": ["TAUNT"]}):
            updated = carddb.fingerprints({**original, **change})
            self.assertNotEqual(updated["behaviorFp"], baseline["behaviorFp"])
            self.assertEqual(updated["statsFp"], baseline["statsFp"])
        self.assertNotEqual(carddb.fingerprints(original, {"text": "Draw 2 cards."})["behaviorFp"],
                            baseline["behaviorFp"])

    def test_name_set_rarity_and_order_do_not_matter(self):
        a = card("A_001", mechanics=["TAUNT", "BATTLECRY"], races=["BEAST", "DEMON"], name="Old name")
        b = card("A_001", mechanics=["BATTLECRY", "TAUNT"], races=["DEMON", "BEAST"], name="New name", rarity="EPIC", set="TGT")
        self.assertEqual(card_version(a), card_version(a, card("A_001", name="English")))
        self.assertEqual(card_version(a), card_version(b))
        self.assertEqual(len(card_version(a)), 12)
        int(card_version(a), 16)   # 十六进制

    def test_values_keywords_and_chinese_text_change_it(self):
        base = card_version(card("A_001"))
        for changed in (card("A_001", cost=2), card("A_001", attack=5), card("A_001", health=0),
                        card("A_001", mechanics=["TAUNT"]), card("A_001", type="SPELL"),
                        card("A_001", collectible=False), card("A_001", text="Deal 2 damage.")):
            self.assertNotEqual(card_version(changed), base, changed)

    def test_english_text_counts_and_layout_does_not(self):
        zh = card("A_001", text="造成 2 点伤害。")
        self.assertNotEqual(card_version(zh, card("A_001", text="Deal 2.")), card_version(zh, card("A_001", text="Deal 3.")))
        self.assertEqual(card_version(zh, card("A_001", text="<b>Deal</b> 2.\n")),
                         card_version(zh, card("A_001", text="Deal 2.")))

    def test_generated_rows_carry_the_version(self):
        import gen_league_facts as gen
        zh, en = card("A_001", text="造成 2 点伤害。"), card("A_001", text="Deal 2.")
        row = gen.row(zh, en)
        self.assertEqual(row["fp"], card_version(zh, en))
        self.assertEqual(http_date(UPSTREAM), "2026-12-10")
        self.assertEqual(http_date("not a date"), "")


class DeltaTests(LeagueCase):
    def test_delta_keeps_before_and_after_of_every_touched_card(self):
        old = {"zh": by_id([card("A_001", cost=2), card("A_002"), card("A_003")]),
               "en": by_id([card("A_001", cost=2), card("A_002"), card("A_003")])}
        new = {"zh": by_id([card("A_001", cost=3), card("A_002"), card("A_004")]),
               "en": by_id([card("A_001", cost=3, text="Now three."), card("A_002"), card("A_004")])}
        delta = make_delta(old, new, "2026-12-10-abcdef01", "2026-12-10", UPSTREAM, {}, "base")
        self.assertEqual([(c["id"], c["change"]) for c in delta["cards"]],
                         [("A_001", "changed"), ("A_003", "removed"), ("A_004", "added")])
        changed = delta["cards"][0]
        self.assertEqual(changed["fields"], {"zh": {"cost": [2, 3]}, "en": {"cost": [2, 3], "text": [None, "Now three."]}})
        self.assertEqual(changed["before"]["zh"]["cost"], 2)
        self.assertEqual(changed["after"]["zh"]["cost"], 3)
        self.assertEqual(delta["cards"][1]["before"]["zh"]["name"], "A_003")
        self.assertEqual(delta["cards"][2]["after"]["zh"]["name"], "A_004")

    def test_hint_lists_and_other_game_modes_are_not_card_changes(self):
        bg = {"set": "BATTLEGROUNDS", "collectible": False}
        old = {"zh": by_id([card("A_001", mechanics=["TAUNT", "BATTLECRY"]), card("A_002"), card("A_003"), card("BG_001", attack=1, **bg)]),
               "en": by_id([card("A_001", mechanics=["BATTLECRY", "TAUNT"]), card("A_002"), card("A_003"), card("BG_001", attack=1, **bg)])}
        new = {"zh": by_id([card("A_001", mechanics=["BATTLECRY", "TAUNT"]), card("A_002"), card("A_003", cost=2), card("BG_001", attack=9, **bg)]),
               "en": by_id([card("A_001", mechanics=["TAUNT", "BATTLECRY"]), card("A_002", referencedTags=["TAUNT"]),
                           card("A_003", cost=2), card("BG_001", attack=9, **bg)])}
        delta = make_delta(old, new, "s", "2026-12-10", "", {}, "base")
        self.assertEqual([(c["id"], c["change"]) for c in delta["cards"]], [("A_003", "changed")])
        self.assertEqual(delta["cards"][0]["fields"], {"zh": {"cost": [1, 2]}, "en": {"cost": [1, 2]}})
        self.assertEqual(delta["skipped"], 1)          # 战棋的卡变了只记张数

    def _two_updates(self, db):
        s0 = {"zh": by_id([card("A_001", cost=2)]), "en": by_id([card("A_001", cost=2)])}
        s1 = {"zh": by_id([card("A_001", cost=3), card("A_005")]), "en": by_id([card("A_001", cost=3), card("A_005")])}
        s2 = {"zh": by_id([card("A_001", cost=4)]), "en": by_id([card("A_001", cost=4)])}
        first = make_delta(s0, s1, "s1", "2026-12-10", "", {}, "base")
        second = make_delta(s1, s2, "s2", "2026-12-12", "", {}, "s1")
        write_delta(db, first)
        write_delta(db, second)
        index = {"schemaVersion": 1, "source": "hearthstonejson/latest", "snapshots": [
            {"id": "base", "baseline": True}, {"id": "s1", "file": "changes/s1.json"}, {"id": "s2", "file": "changes/s2.json"}]}
        write_index(db, index)
        return read_index(db)

    def test_net_changes_merge_updates(self):
        db = self.tmp_path / "db"
        index = self._two_updates(db)
        net = net_changes(db, index, None, None)
        self.assertEqual(sorted(net), ["A_001"])          # A_005 加了又删, 净变化没有它
        self.assertEqual((net["A_001"]["before"]["zh"]["cost"], net["A_001"]["after"]["zh"]["cost"]), (2, 4))
        later = net_changes(db, index, "s1", None)
        self.assertEqual((later["A_001"]["before"]["zh"]["cost"], later["A_001"]["after"]["zh"]["cost"]), (3, 4))
        self.assertEqual((later["A_005"]["before"]["zh"]["name"], later["A_005"]["after"]), ("A_005", None))
        self.assertEqual(net_changes(db, index, "base", "s1")["A_005"]["before"], None)
        with self.assertRaises(SystemExit):
            net_changes(db, index, "nope", None)

    def test_files_are_json_with_one_record_per_line(self):
        db = self.tmp_path / "db"
        self._two_updates(db)
        lines = (db / "changes" / "s1.json").read_text(encoding="utf-8").splitlines()
        self.assertTrue(lines[0].startswith('{"schemaVersion": 1') and lines[0].endswith('"cards": ['))
        self.assertEqual([json.loads(l.rstrip(","))["id"] for l in lines[1:-1]], ["A_001", "A_005"])
        self.assertEqual(lines[-1], "]}")
        self.assertEqual(len(json.loads((db / "index.json").read_text(encoding="utf-8"))["snapshots"]), 3)


class UpdateTests(LeagueCase):
    def _root(self, tables):
        root = self.tmp_path / "repo"
        for lang, cards in tables.items():
            path = carddb.paths(root)[lang]
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(dump_cards(slim_cards(cards)))
        return root

    def _serve(self, zh, en, updated=UPSTREAM):
        served = {URL: pack(zh, updated), URL_EN: pack(en, updated)}
        self.monkeypatch.setattr(carddb, "fetch_table", lambda url, **kw: served[url])

    def _update(self, root):
        with contextlib.redirect_stdout(io.StringIO()) as out:
            code = carddb.cmd_update(root, regenerate=False)
        return code, out.getvalue()

    def test_first_update_keeps_the_old_tables_as_baseline_and_writes_a_delta(self):
        old = [card("A_001", cost=2), card("A_002"), card("A_003")]
        new = [card("A_001", cost=3), card("A_002"), card("A_004", text="New")]
        root = self._root({"zh": old, "en": old})
        self._serve(new, new)
        code, out = self._update(root)
        self.assertEqual(code, 0, out)
        p = carddb.paths(root)
        self.assertEqual([s.get("baseline") for s in read_index(p["db"])["snapshots"]], [True, None])
        snap = read_index(p["db"])["snapshots"][1]
        self.assertEqual((snap["date"], snap["added"], snap["changed"], snap["removed"]), ("2026-12-10", 1, 1, 1))
        self.assertEqual(snap["id"], f"2026-12-10-{__import__('hashlib').sha256(dump_cards(slim_cards(new))).hexdigest()[:8]}")
        delta = json.loads((p["db"] / snap["file"]).read_text(encoding="utf-8"))
        self.assertEqual({c["id"]: c["change"] for c in delta["cards"]}, {"A_001": "changed", "A_003": "removed", "A_004": "added"})
        self.assertEqual(delta["base"], read_index(p["db"])["snapshots"][0]["id"])
        self.assertEqual(by_id(json.loads(p["zh"].read_bytes().decode("utf-8")))["A_001"]["cost"], 3)   # 盘上是最新的表
        for piece in ("卡表更新", "新增 1 张, 移除 1 张, 修改 1 张", "A_001 A_001  cost 2 -> 3", "可收藏的变了 3 张"):
            self.assertIn(piece, out)

    def test_nothing_changes_when_the_tables_are_already_current(self):
        tables = [card("A_001")]
        root = self._root({"zh": tables, "en": tables})
        self._serve(tables, tables)
        code, out = self._update(root)
        self.assertEqual((code, out.strip()), (0, "卡表已是最新(快照 无)"))
        self.assertFalse(carddb.paths(root)["db"].exists())

    def test_a_failed_download_leaves_everything_alone(self):
        tables = [card("A_001")]
        root = self._root({"zh": tables, "en": tables})
        before = {name: carddb.paths(root)[name].read_bytes() for name in ("zh", "en")}

        def boom(url, **kw):
            raise RuntimeError("卡表下载失败(共 3 次尝试): down")

        self.monkeypatch.setattr(carddb, "fetch_table", boom)
        with contextlib.redirect_stderr(io.StringIO()):
            code = carddb.cmd_update(root, regenerate=False)
        self.assertEqual(code, 1)
        self.assertEqual({name: carddb.paths(root)[name].read_bytes() for name in ("zh", "en")}, before)
        self.assertFalse(carddb.paths(root)["db"].exists())

    def test_stale_cards_are_listed_after_an_update(self):
        tables = [card("A_001")]
        root = self._root({"zh": tables, "en": tables})
        sets = carddb.paths(root)["sets"]
        sets.mkdir(parents=True)
        (sets / "A_001.cs").write_text('[LeagueCard("A_001", Version = "000000000000")]\n', encoding="utf-8")
        facts(carddb.paths(root)["facts"][0], [{"id": "A_001", "fp": "abc"}])
        self._serve([card("A_001", cost=9)], [card("A_001", cost=9)])
        code, out = self._update(root)
        self.assertEqual(code, 0)
        self.assertIn("要复核的卡: 1 张", out)
        self.assertIn("A_001  文件里 000000000000  现在 abc", out)


class PinTests(LeagueCase):
    def _root(self):
        root = self.tmp_path / "repo"
        sets = carddb.paths(root)["sets"]
        sets.mkdir(parents=True)
        (sets / "A_001.cs").write_text(
            'namespace X\n{\n    // 说明里也可能出现 [LeagueCard("A_009", Version = "eeeeee")] 这种例子吗: 不该出现\n'
            '    [LeagueCard("A_001", Dbf = 7, Version = "000000000000")]\n    internal static class A_001 { }\n}\n',
            encoding="utf-8")
        (sets / "A_002.cs").write_text('[LeagueCard("A_002", Version = "ffffffffffff")]\n', encoding="utf-8")
        facts(carddb.paths(root)["facts"][0], [{"id": "A_001", "fp": "abc"}, {"id": "A_003", "fp": "abc"}])
        return root

    def test_pins_are_read_from_every_card_file(self):
        pins = read_pins(carddb.paths(self._root())["sets"])
        self.assertEqual({cid: [v for _, v in rows] for cid, rows in pins.items()},
                         {"A_001": ["000000000000"], "A_002": ["ffffffffffff"]})   # 注释里举的例子不算

    def test_stale_names_cards_whose_version_is_not_the_current_one(self):
        p = carddb.paths(self._root())
        self.assertEqual([(s["id"], s["pinned"], s["now"]) for s in stale(p)],
                         [("A_001", "000000000000", "abc"), ("A_002", "ffffffffffff", "")])
        self.assertEqual(fact_versions(p), {"A_001": "abc", "A_003": "abc"})

    def test_a_base_row_card_with_no_version_and_no_definition_row_is_not_stale(self):
        root = self.tmp_path / "repo-base"
        sets = carddb.paths(root)["sets"]
        sets.mkdir(parents=True)
        (sets / "A_004.cs").write_text('[LeagueCard("A_004", 7)]\n', encoding="utf-8")
        facts(carddb.paths(root)["facts"][0], [{"id": "A_001", "fp": "abc"}])
        self.assertEqual(stale(carddb.paths(root)), [])

    def test_bump_rewrites_only_the_named_cards(self):
        p = carddb.paths(self._root())
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()) as err:
            done = bump(p, ["A_001", "A_002", "A_040"])
        self.assertEqual([(cid, old, new) for cid, _, old, new in done], [("A_001", "000000000000", "abc")])
        text = (p["sets"] / "A_001.cs").read_text(encoding="utf-8")
        self.assertIn('[LeagueCard("A_001", Dbf = 7, Version = "abc")]', text)
        self.assertIn('[LeagueCard("A_009", Version = "eeeeee")]', text)       # 注释里的例子没动
        self.assertIn('Version = "ffffffffffff"', (p["sets"] / "A_002.cs").read_text(encoding="utf-8"))
        self.assertIn("A_002: 卡牌定义里没有这张卡", err.getvalue())
        self.assertIn("A_040: Sets/League 下没有这张卡的 [LeagueCard] 标记", err.getvalue())
        self.assertEqual([s["id"] for s in stale(p)], ["A_002"])
