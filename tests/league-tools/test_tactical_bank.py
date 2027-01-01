"""K5 战术题库(tools/league/tactical_bank.py): 严格 JSON、正反例配对、开发集与盲测集隔离、报告器口径、候选池采集、牌表家族标注。

夹具全是手造的: 题库、结果文件和一个小记录库(索引加三局记录, 格式 solostone-replay/1 的字段说明在
replay_from_log.py 开头)。真实记录库(data/replay-records)只做一次冒烟读取, 只核计数, 不打印内容; 库不在就跳过。"""
import contextlib
import copy
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import tactical_bank as tb  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
REAL_STORE = ROOT / "data" / "replay-records"


def record(rid, archetype="aggro", polarity="positive", file="g-a.json", step=3, seat=1,
           family=("fam-a1", "fam-a2"), split="dev", goal="lethal", pair=None, **extra):
    base = {
        "id": rid, "archetype": archetype, "polarity": polarity,
        "position": {"kind": "replay-record", "file": file, "step": step, "seat": seat, "builder": None, "params": {}},
        "rules_version": "abc123", "deck_version": {"1": "v1", "2": "v2"}, "deck_family": {"1": family[0], "2": family[1]},
        "seed": 7, "legal": None, "time_budget_ms": 200,
        "goal": {"kind": goal, "judge": "judge-x", "params": {}},
        "pair": pair,
        "changes": [] if polarity == "positive" else [{"field": "board.p2[0].taunt", "from": False, "to": True}],
        "solutions": [["attack:1>0"]] if polarity == "positive" else [],
        "stochastic": None,
        "isolation": {"split": split, "variant_of": None, "reviewed_failures": 0},
    }
    base.update(extra)
    return base


def full_bank():
    """四类各一对正反例, 每对占自己的来源局和家族。"""
    return {"format": tb.BANK_FORMAT, "records": [
        record("A1"), record("A2", polarity="negative", pair="A1"),
        record("M1", "midrange", file="g-m.json", step=5, family=("fam-m1", "fam-m2"), goal="survive"),
        record("M2", "midrange", "negative", file="g-m.json", step=5, family=("fam-m1", "fam-m2"), goal="survive", pair="M1"),
        record("C1", "control", file="g-c.json", step=9, family=("fam-c1", "fam-c2"), goal="hold"),
        record("C2", "control", "negative", file="g-c.json", step=9, family=("fam-c1", "fam-c2"), goal="defend", pair="C1"),
        record("O1", "otk", file="g-o.json", step=11, family=("fam-o1", "fam-o2"), goal="otk",
               solutions=[["play:a", "play:b"], ["play:b", "play:a"]]),
        record("O2", "otk", "negative", file="g-o.json", step=11, family=("fam-o1", "fam-o2"), goal="otk", pair="O1"),
    ]}


def run(rid, method="model", fallback=False, goal_met=None, false_alarm=None, defended=None, route=None, routes_ok=1, seed=0):
    return {"id": rid, "method": method, "choice": 0, "fallback": fallback, "elapsed_ms": 1.5, "seed": seed,
            "judge": {"goal_met": goal_met, "false_alarm": false_alarm, "defended": defended, "route": route, "routes_ok": routes_ok}}


def results(runs):
    return {"format": tb.RESULTS_FORMAT, "bank": "bank.json", "runs": runs}


def write_json(path, obj, text=None):
    path.write_text(text if text is not None else json.dumps(obj, ensure_ascii=False), encoding="utf-8")
    return path


class TmpCase(unittest.TestCase):
    def setUp(self):
        self.tmp = Path(self.enterContext(tempfile.TemporaryDirectory()))

    def assert_invalid(self, obj, fragment):
        errors = tb.validate_bank(obj, require_all=False)
        self.assertTrue(any(fragment in e for e in errors), errors)


class StrictJsonTests(TmpCase):
    def test_nan_and_infinity_rejected(self):
        for token in ("NaN", "Infinity", "-Infinity"):
            path = write_json(self.tmp / "b.json", None, text='{"format": "x", "seed": %s}' % token)
            with self.assertRaises(tb.BankError, msg=token):
                tb.load_json(path)

    def test_duplicate_key_rejected(self):
        path = write_json(self.tmp / "b.json", None, text='{"format": "a", "format": "b"}')
        with self.assertRaisesRegex(tb.BankError, "duplicate key 'format'"):
            tb.load_json(path)

    def test_unknown_and_missing_keys_rejected(self):
        bank = full_bank()
        bank["records"][0]["extra"] = 1
        self.assert_invalid(bank, "records[0]: unknown key 'extra'")
        bank = full_bank()
        del bank["records"][1]["changes"]
        self.assert_invalid(bank, "records[1]: missing key 'changes'")
        bank = full_bank()
        bank["records"][2]["goal"]["kind"] = "win"
        self.assert_invalid(bank, "records[2].goal.kind: 'win' is not one of")

    def test_wrong_format_rejected(self):
        bank = full_bank()
        bank["format"] = "solostone-tactical-bank/2"
        self.assertEqual(tb.validate_bank(bank), ["bank.format: expected 'solostone-tactical-bank/1', got 'solostone-tactical-bank/2'"])

    def test_clean_bank_validates(self):
        self.assertEqual(tb.validate_bank(full_bank()), [])


class PairTests(TmpCase):
    def test_level_seed_and_synthetic_inputs_are_fixed_in_a_pair(self):
        for key in ("level", "seed", "params"):
            bank = tb.load_bank(ROOT / "data/league/tactical-dev.json")
            pos, neg = bank["records"][:2]
            if key == "level":
                pos["pair"] = neg["id"] = "L2-burn-neg"
                self.assert_invalid(bank, "a pair stays in one level")
            elif key == "seed":
                neg["seed"] += 1
                self.assert_invalid(bank, "a pair needs the same seed")
            else:
                neg["position"]["params"]["mana"]["1"] += 1
                self.assert_invalid(bank, "position.params")

    def test_two_changes_rejected(self):
        bank = full_bank()
        bank["records"][1]["changes"].append({"field": "p2.hero.health", "from": 12, "to": 20})
        self.assert_invalid(bank, "records[1].changes: a negative changes exactly one condition")

    def test_negative_needs_positive_on_the_same_position(self):
        bank = full_bank()
        bank["records"][1]["pair"] = "M1"
        self.assert_invalid(bank, "records[1].position.file: a negative sits on its positive's position")
        bank = full_bank()
        bank["records"][1]["pair"] = "O2"
        self.assert_invalid(bank, "records[1].pair: 'O2' is not a positive")
        bank = full_bank()
        bank["records"][1]["pair"] = None
        self.assert_invalid(bank, "records[1].pair: a negative names the positive")
        bank = full_bank()
        bank["records"][1]["position"]["step"] = 4
        self.assert_invalid(bank, "records[1].position.step: a negative sits on its positive's position")

    def test_positive_back_reference_must_point_back(self):
        bank = full_bank()
        bank["records"][0]["pair"] = "O2"
        self.assert_invalid(bank, "records[0].pair: 'O2' does not point back at this positive")
        bank = full_bank()
        bank["records"][0]["pair"] = "A2"
        self.assertEqual(tb.validate_bank(bank), [])

    def test_positive_needs_solution_negative_none(self):
        bank = full_bank()
        bank["records"][0]["solutions"] = []
        self.assert_invalid(bank, "records[0].solutions: a positive declares at least one solution")
        bank = full_bank()
        bank["records"][1]["solutions"] = [["x"]]
        self.assert_invalid(bank, "records[1].solutions: a negative has no solutions")

    def test_each_archetype_needs_a_pair_and_first_batch_needs_all_four(self):
        bank = full_bank()
        bank["records"] = bank["records"][:2]
        self.assertTrue(any("archetype midrange: missing (the first batch needs all four)" in e for e in tb.validate_bank(bank)))
        self.assertEqual(tb.validate_bank(bank, require_all=False), [])
        bank = full_bank()
        bank["records"] = bank["records"][:5] + bank["records"][6:]
        self.assert_invalid(bank, "archetype control: no positive/negative pair")

    def test_stochastic_bounds(self):
        bank = full_bank()
        bank["records"][0]["stochastic"] = {"seeds": 4, "hits": 5}
        self.assert_invalid(bank, "records[0].stochastic.hits: 5 is not within 0..4")
        bank = full_bank()
        bank["records"][0]["stochastic"] = {"seeds": 0, "hits": 0}
        self.assert_invalid(bank, "records[0].stochastic.seeds: at least one seed")

    def test_synthetic_position_shape(self):
        bank = full_bank()
        for i in (0, 1):
            bank["records"][i]["position"] = {"kind": "synthetic", "file": None, "step": None, "seat": 1, "builder": "LethalBoard", "params": {"mana": 8}}
        self.assertEqual(tb.validate_bank(bank), [])
        bank["records"][0]["position"]["builder"] = None
        self.assert_invalid(bank, "records[0].position.builder: a synthetic position names the engine-side builder")
        bank = full_bank()
        bank["records"][0]["position"]["params"] = {"mana": 8}
        self.assert_invalid(bank, "records[0].position: builder and params belong to a synthetic position")


class IsolationTests(TmpCase):
    def test_same_source_game_across_splits_rejected(self):
        bank = full_bank()
        bank["records"][3]["isolation"]["split"] = "blind"
        self.assert_invalid(bank, "M2: source game g-m.json is already in dev, cannot also be in blind")

    def test_same_family_across_splits_rejected(self):
        bank = full_bank()
        bank["records"][2]["isolation"]["split"] = "blind"
        bank["records"][3]["isolation"]["split"] = "blind"
        bank["records"][1]["deck_family"]["2"] = "fam-m1"
        self.assert_invalid(bank, "deck family fam-m1 (seat 1) is already in dev, cannot also be in blind")

    def test_variant_chain_across_splits_rejected(self):
        bank = full_bank()
        bank["records"].append(record("A1b", file="g-z.json", step=2, family=("fam-z1", "fam-z2"), split="blind", pair=None,
                                      isolation={"split": "blind", "variant_of": "A1", "reviewed_failures": 0}))
        self.assert_invalid(bank, "A1b: variant family of A1 is already in dev, cannot also be in blind")
        bank["records"][8]["isolation"]["variant_of"] = "A1b"
        self.assert_invalid(bank, "variant_of forms a cycle")

    def test_reviewed_failures_stay_in_dev(self):
        bank = full_bank()
        bank["records"].append(record("A1c", file="g-y.json", step=2, family=("fam-y1", "fam-y2"), split="blind",
                                      isolation={"split": "blind", "variant_of": None, "reviewed_failures": 2}))
        self.assert_invalid(bank, "records[8].isolation: a position whose failures were reviewed repeatedly stays in dev")
        bank["records"][8]["isolation"]["reviewed_failures"] = 0
        self.assertEqual(tb.validate_bank(bank), [])

    def test_duplicate_id_rejected(self):
        bank = full_bank()
        bank["records"].append(record("A1", file="g-q.json", step=1, family=("fam-q1", "fam-q2")))
        self.assert_invalid(bank, "duplicate id 'A1'")


class ReportTests(TmpCase):
    def test_action_pairs_require_defense_even_without_a_false_alarm(self):
        bank = tb.load_bank(ROOT / "data/league/tactical-actions-dev.json")
        self.assertEqual(tb.validate_bank(bank), [])
        self.assertTrue(all(r["legal"] and r["isolation"]["split"] == "dev" for r in bank["records"]))
        for defended, hit, total in [(False, 0, 1), (None, 0, 0), (True, 1, 1)]:
            runs = [run("L1-avoid-self-pos", goal_met=True),
                    run("L1-avoid-self-neg", false_alarm=False, defended=defended)]
            level = tb.report(bank, results(runs))["by_method_level"]["model"]["dev"]["L1"]
            self.assertEqual(level["paired"], {"hit": hit, "of": total})

    def test_development_levels_require_both_sides_and_a_real_defense(self):
        bank = tb.load_bank(ROOT / "data/league/tactical-dev.json")
        tb.validate_bank(bank)
        self.assertTrue(all(r["legal"] and r["isolation"]["split"] == "dev" for r in bank["records"]))
        runs = [run("L1-burn-pos", goal_met=True), run("L1-burn-neg", false_alarm=False),
                run("L1-attack-pos", goal_met=True), run("L1-attack-neg", fallback=True),
                run("L3-reserve-pos", goal_met=True), run("L3-reserve-neg", false_alarm=False, defended=False)]
        report = tb.report(bank, results(runs))
        levels = report["by_method_level"]["model"]["dev"]
        self.assertEqual(levels["L1"]["paired"], {"hit": 1, "of": 1})
        self.assertEqual(levels["L1"]["fallback"], 1)
        self.assertEqual(levels["L2"]["paired"]["of"], 0)
        self.assertEqual(len(levels["L2"]["missing"]), 6)
        self.assertEqual(levels["L3"]["paired"], {"hit": 0, "of": 1})
        self.assertIn("L3", tb.format_report(report))

    RUNS = [
        run("A1", "model", goal_met=True), run("A2", "model", false_alarm=True),
        run("M1", "model", goal_met=False), run("M2", "model", fallback=True, false_alarm=True),
        run("C1", "model", goal_met=True), run("C2", "model", false_alarm=False, defended=False),
        run("O1", "model", goal_met=True, route=0, routes_ok=1), run("O2", "model", false_alarm=False),
        run("A1", "search", goal_met=True), run("A2", "search", false_alarm=False),
        run("C1", "search", goal_met=True), run("C2", "search", false_alarm=False, defended=True),
        run("O1", "search", goal_met=True, route=1, routes_ok=1), run("O2", "search", false_alarm=False),
    ]

    def test_hand_counted_numbers(self):
        rep = tb.report(full_bank(), results(self.RUNS))
        model = rep["by_method"]["model"]["all"]
        # 裸模型: 8 次运行, M2 回退不进分母; 正例 A1 M1 C1 O1 中命中 3; 反例 A2 C2 O2 中误报 1 (A2);
        # defend 目标只有 C2, 漏防 1; 两条解的只有 O1, 选中路线 1; 路线可执行 4/5 (O1 两条只核实一条)。
        self.assertEqual((model["runs"], model["valid"], model["fallback"]), (8, 7, 1))
        self.assertEqual(model["fallback_ids"], ["M2"])
        self.assertEqual(model["solved"], {"hit": 3, "of": 4})
        self.assertEqual(model["false_alarm"], {"hit": 1, "of": 3})
        self.assertEqual(model["missed_defend"], {"hit": 1, "of": 1})
        self.assertEqual(model["on_route"], {"hit": 1, "of": 1})
        self.assertEqual(model["route_validity"], {"ok": 4, "total": 5})
        self.assertEqual(model["missing"], [])
        search = rep["by_method"]["search"]["all"]
        # 等时搜索: 6 次运行, 中速那对没跑; 命中 3/3, 误报 0/3, 漏防 0/1, 路线 1/1, 可执行 3/4。
        self.assertEqual((search["runs"], search["valid"], search["fallback"]), (6, 6, 0))
        self.assertEqual(search["solved"], {"hit": 3, "of": 3})
        self.assertEqual(search["false_alarm"], {"hit": 0, "of": 3})
        self.assertEqual(search["missed_defend"], {"hit": 0, "of": 1})
        self.assertEqual(search["on_route"], {"hit": 1, "of": 1})
        self.assertEqual(search["route_validity"], {"ok": 3, "total": 4})
        self.assertEqual(search["missing"], ["M1", "M2"])
        self.assertEqual(rep["by_method_archetype"]["model"]["aggro"]["solved"], {"hit": 1, "of": 1})
        self.assertNotIn("midrange", rep["by_method_archetype"]["search"])
        self.assertEqual(rep["records"], 8)
        self.assertEqual(rep["runs"], 14)

    def test_split_breakdown(self):
        bank = full_bank()
        for i in (2, 3):
            bank["records"][i]["isolation"]["split"] = "blind"
        rep = tb.report(bank, results(self.RUNS))
        self.assertEqual(rep["by_method"]["model"]["dev"]["solved"], {"hit": 3, "of": 3})
        self.assertEqual(rep["by_method"]["model"]["blind"]["runs"], 2)
        self.assertEqual(rep["by_method"]["model"]["blind"]["solved"], {"hit": 0, "of": 1})
        self.assertEqual(rep["by_method"]["model"]["blind"]["missing"], [])
        self.assertEqual(rep["by_method"]["search"]["blind"]["missing"], ["M1", "M2"])

    def test_unknown_id_and_duplicate_run_rejected(self):
        with self.assertRaisesRegex(tb.BankError, "runs\\[0\\].id: 'X9' is not in the bank"):
            tb.report(full_bank(), results([run("X9")]))
        with self.assertRaisesRegex(tb.BankError, "runs\\[1\\]: 'A1' model seed 0 runs twice"):
            tb.report(full_bank(), results([run("A1"), run("A1")]))
        self.assertEqual(tb.report(full_bank(), results([run("A1", seed=0), run("A1", seed=1)]))["runs"], 2)

    def test_fallback_is_listed_not_counted(self):
        rep = tb.report(full_bank(), results([run("A1", fallback=True, goal_met=True), run("A2", fallback=True)]))
        model = rep["by_method"]["model"]["all"]
        self.assertEqual((model["valid"], model["fallback"], model["fallback_ids"]), (0, 2, ["A1", "A2"]))
        self.assertEqual(model["solved"], {"hit": 0, "of": 0})
        self.assertEqual(model["false_alarm"], {"hit": 0, "of": 0})
        self.assertEqual(model["route_validity"], {"ok": 0, "total": 0})

    def test_stochastic_runs_listed_by_seed(self):
        bank = full_bank()
        bank["records"][6]["stochastic"] = {"seeds": 4, "hits": 3}
        rep = tb.report(bank, results([run("O1", seed=0, goal_met=True, routes_ok=2), run("O1", seed=1, goal_met=False, routes_ok=2)]))
        self.assertEqual(rep["stochastic"]["O1"], {"declared": {"seeds": 4, "hits": 3},
                                                   "runs": {"model": [{"seed": 0, "goal_met": True}, {"seed": 1, "goal_met": False}]}})

    def test_results_file_strictness(self):
        bad = run("A1")
        bad["score"] = 0.9
        with self.assertRaisesRegex(tb.BankError, "runs\\[0\\]: unknown key 'score'"):
            tb.report(full_bank(), results([bad]))
        path = write_json(self.tmp / "r.json", None, text=json.dumps(results(self.RUNS)).replace('"elapsed_ms": 1.5', '"elapsed_ms": NaN', 1))
        with self.assertRaisesRegex(tb.BankError, "non-finite number NaN"):
            tb.load_results(path)

    def test_text_report_mentions_every_reading(self):
        text = tb.format_report(tb.report(full_bank(), results(self.RUNS)))
        self.assertIn("solved", text)
        self.assertIn("false_alarm", text)
        self.assertIn("missed_defend", text)
        self.assertIn("on_route", text)
        rows = [" ".join(line.split()) for line in text.splitlines()]
        self.assertIn("model all 8 7 1 0 3/4 1/3 1/1 1/1 4/5", rows)
        self.assertIn("search all 6 6 0 2 3/3 0/3 0/1 1/1 3/4", rows)


class CollectTests(TmpCase):
    def make_store(self):
        root = self.tmp / "store"
        (root / "records").mkdir(parents=True)

        def step(actor, kind, block, turn, card=None, target=None):
            return {"actor": actor, "kind": kind, "block": block,
                    "source": {"player": actor, "zone": "HAND", "kind": "SPELL", "pos": 1, "card": card} if card else None,
                    "target": target, "position": 1 if card else None, "pick": None, "legal": None, "turn": turn,
                    "draws": [], "state": {"turn": turn, "p1": {}, "p2": {}}}

        def record(session, game, local, steps):
            return {"format": "solostone-replay/1", "source": {"session": session, "game": game, "start": "10:00:00.000"},
                    "first_player": 1, "local_player": local,
                    "players": {"1": {"hero": "HERO_07a", "power": "CS2_056_H1", "local": local == 1},
                                "2": {"hero": "HERO_06a", "power": "CS2_056_H1", "local": local == 2}},
                    "mulligan": {"1": {"opening": ["A", "B", "C"], "keep": ["A"], "draws": []},
                                 "2": {"opening": ["D", "E", "F"], "keep": ["D", "E"], "draws": []}},
                    "steps": steps, "final": {"turn": 9, "p1": {}, "p2": {}}, "result": {"winner": 1}, "skipped_lines": 0,
                    "block_types": {}}

        def entry(file, session, game, local, steps, classes, replay):
            return {"file": file, "session": session, "game": game, "local_player": local, "winner": 1, "local_won": local == 1,
                    "players": {"1": {"hero": "HERO_07a", "class": classes[0], "power": "x"}, "2": {"hero": "HERO_06a", "class": classes[1], "power": "x"}},
                    "steps": steps, "replay": replay}

        steps1 = [step(1, "option", "PLAY", 2, card="X"), step(2, "block", "PLAY", 3, card="Y"),
                  step(2, "end_turn", None, 3), step(1, "end_turn", None, 2)]
        steps2 = [step(2, "block", "PLAY", 1, card="Z"), step(1, "option", "ATTACK", 2, card="X", target={"player": 2, "zone": "PLAY", "kind": "MINION", "pos": 1, "card": "Z"}),
                  step(1, "option", "PLAY", 2, card="W"), step(1, "end_turn", None, 2)]
        steps3 = [step(1, "option", "PLAY", 2, card="Q"), step(1, "end_turn", None, 2)]
        write_json(root / "records" / "game-s1-1.json", record("s1", 1, 1, steps1))
        write_json(root / "records" / "game-s1-2.json", record("s1", 2, 1, steps2))
        write_json(root / "records" / "game-s2-1.json", record("s2", 1, 1, steps3))
        entries = [
            entry("game-s1-1.json", "s1", 1, 1, 4, ("WARLOCK", "PRIEST"),
                  {"stage": "step", "fully_matched": True, "steps_compared": 4, "steps_matched": 4, "first_mismatch_step": -1}),
            entry("game-s1-2.json", "s1", 2, 1, 4, ("WARLOCK", "ROGUE"),
                  {"stage": "step", "fully_matched": False, "steps_compared": 4, "steps_matched": 2, "first_mismatch_step": 2}),
            entry("game-s2-1.json", "s2", 1, 1, 2, ("ROGUE", "PRIEST"), None),
        ]
        write_json(root / "index.json", {"format": "solostone-replay-store/1", "generated": "x", "games": 3, "entries": entries})
        return root

    def test_only_aligned_games_both_seats(self):
        doc = tb.collect_candidates(self.make_store())
        self.assertEqual(tb._validate_candidates(doc), [])
        summary = doc["summary"]
        # 三局: 对齐 1, 部分 1, 没查 1; 只收对齐那局: 换牌两座 + 四步 = 6 条候选。
        self.assertEqual(summary["games"], {"aligned": 1, "partial": 1, "unchecked": 1, "total": 3, "included": 1})
        self.assertEqual(summary["candidates"]["total"], 6)
        self.assertEqual(summary["candidates"]["by_seat"], {"1": 3, "2": 3})
        self.assertEqual(summary["candidates"]["by_alignment"], {"aligned": 6, "partial": 0})
        self.assertEqual(summary["candidates"]["by_class"], {"PRIEST": 3, "WARLOCK": 3})
        self.assertEqual(summary["candidates"]["by_kind"], {"block": 1, "end_turn": 2, "mulligan": 2, "option": 1})
        self.assertEqual(summary["candidates"]["by_game"], {"game-s1-1.json": {"1": 3, "2": 3}})
        first = doc["candidates"][0]
        self.assertEqual((first["step"], first["seat"], first["phase"], first["kind"], first["action"]["keep"]), (-1, 1, "mulligan", "mulligan", ["A"]))
        option = next(c for c in doc["candidates"] if c["kind"] == "option")
        self.assertEqual((option["file"], option["step"], option["seat"], option["turn"], option["block"]), ("game-s1-1.json", 0, 1, 2, "PLAY"))
        self.assertEqual((option["action"]["source"], option["action"]["position"]), ("X", 1))
        self.assertEqual((option["deck_version"], option["deck_family"], option["aligned"]), ({"1": None, "2": None}, {"1": None, "2": None}, True))
        self.assertTrue(all(c["file"] == "game-s1-1.json" for c in doc["candidates"]))
        game = doc["games"][0]
        self.assertEqual((game["local_won"], game["winner"], game["classes"], game["status"]), (True, 1, {"1": "WARLOCK", "2": "PRIEST"}, "aligned"))
        self.assertNotIn("local_won", option)

    def test_partial_includes_steps_before_first_mismatch(self):
        doc = tb.collect_candidates(self.make_store(), partial=True)
        summary = doc["summary"]
        # 部分对齐那局第一处对不上在第 2 步, 只收第 0、1 步和两座换牌, 共 4 条, 标记未对齐; 没查的那局照旧不收。
        self.assertEqual(summary["games"]["included"], 2)
        self.assertEqual(summary["candidates"]["total"], 10)
        self.assertEqual(summary["candidates"]["by_alignment"], {"aligned": 6, "partial": 4})
        partial = [c for c in doc["candidates"] if c["file"] == "game-s1-2.json"]
        self.assertEqual(sorted(c["step"] for c in partial), [-1, -1, 0, 1])
        self.assertTrue(all(c["aligned"] is False for c in partial))
        self.assertEqual(summary["candidates"]["by_class"], {"PRIEST": 3, "ROGUE": 2, "WARLOCK": 5})

    def test_group_seed_follows_replay_samples(self):
        # 引擎写的记录直接用局号; 日志写的记录是会话名 FNV-1a 异或局号再乘一次, 32 位回绕成有符号。
        self.assertEqual(tb.group_seed("solostone", 42), 42)
        self.assertEqual(tb.group_seed("", 5), 5)
        h = 2166136261
        for byte in b"s1":
            h = ((h ^ byte) * 16777619) % 2 ** 32
        want = ((h ^ 2) * 16777619) % 2 ** 32
        want = want - 2 ** 32 if want >= 2 ** 31 else want
        self.assertEqual(tb.group_seed("s1", 2), want)
        self.assertTrue(all(-2 ** 31 <= tb.group_seed("s%d" % i, i) < 2 ** 31 for i in range(50)))
        doc = tb.collect_candidates(self.make_store())
        self.assertEqual({c["seed"] for c in doc["candidates"]}, {tb.group_seed("s1", 1)})

    def test_store_format_checked(self):
        root = self.make_store()
        index = json.loads((root / "index.json").read_text(encoding="utf-8"))
        index["format"] = "other/1"
        write_json(root / "index.json", index)
        with self.assertRaisesRegex(tb.BankError, "index.json: expected format"):
            tb.collect_candidates(root)

    def test_candidates_file_unknown_key_rejected(self):
        doc = tb.collect_candidates(self.make_store())
        doc["candidates"][0]["winner"] = 1
        self.assertTrue(any("unknown key 'winner'" in e for e in tb._validate_candidates(doc)))


@unittest.skipUnless((REAL_STORE / "index.json").exists(), "no local replay store")
class RealStoreSmoke(unittest.TestCase):
    def test_counts_are_self_consistent(self):
        index = tb.load_json(REAL_STORE / "index.json")
        doc = tb.collect_candidates(REAL_STORE)
        summary = doc["summary"]
        entries = index["entries"]
        self.assertEqual(summary["games"]["total"], len(entries))
        aligned = sum(1 for e in entries if isinstance(e.get("replay"), dict) and e["replay"].get("fully_matched") is True)
        checked = sum(1 for e in entries if isinstance(e.get("replay"), dict))
        self.assertEqual(summary["games"]["aligned"], aligned)
        self.assertEqual(summary["games"]["partial"], checked - aligned)
        self.assertEqual(summary["games"]["unchecked"], len(entries) - checked)
        self.assertEqual(summary["games"]["included"], aligned)
        total = summary["candidates"]["total"]
        self.assertEqual(total, sum(1 for c in doc["candidates"] if c["aligned"]))
        self.assertEqual(summary["candidates"]["by_seat"]["1"] + summary["candidates"]["by_seat"]["2"], total)
        self.assertEqual(sum(summary["candidates"]["by_class"].values()), total)
        self.assertEqual(sum(summary["candidates"]["by_kind"].values()), total)
        by_game = summary["candidates"]["by_game"]
        self.assertEqual(len(by_game), aligned)
        steps = {e["file"]: e["steps"] for e in entries}
        self.assertTrue(all(counts["1"] + counts["2"] == steps[file] + 2 for file, counts in by_game.items()))
        self.assertEqual(tb._validate_candidates(doc), [])
        # 胜负只是来源元数据: 候选行里不许出现。
        self.assertTrue(all("local_won" not in c and "winner" not in c for c in doc["candidates"]))

    def test_annotate_family_on_real_records(self):
        decks = tb.load_meta_decks(ROOT / tb.META_FILE)
        # 环境统计里有的版本没有 deck_id(只有牌表), 家族照样能认, 版本留空。
        self.assertTrue(decks and all(deck["cards"] for deck in decks))
        self.assertTrue(any(deck["deck_id"] is None for deck in decks))
        statuses = {}
        for file in sorted((REAL_STORE / "records").glob("*.json")):
            record = tb.load_json(file)
            for seat in (1, 2):
                played = tb.played_cards(record, seat)
                deck, missing = tb.match_deck(played, decks)
                status = "no-plays" if not played else "unknown" if deck is None else "strays" if missing else "matched"
                statuses[status] = statuses.get(status, 0) + 1
        # 本地库 87 局 174 座: 对上的和容一张的占大多数, 对不上的(自组牌表、偷对手的牌)少数; 只核比例, 不钉死数字。
        self.assertGreaterEqual(statuses.get("matched", 0), 2 * statuses.get("unknown", 0))


class FamilyTests(TmpCase):
    """牌表家族标注: 一座亮出的牌(手牌打出的 + 换牌留下的)全在一副环境统计牌表里就是那副的原型名和 deck_id。"""

    X, Y, Z, W = "TST_001", "TST_002", "TST_003", "TST_004"   # 可收集卡牌 ID 的形状: 最后一段全是数字
    Q, B1, B2 = "TST_101", "TST_201", "TST_202"
    NOPE, STRAY = "TST_901", "TST_902"

    def make_meta(self):
        x, y, z, w, q, b1, b2 = FamilyTests.X, FamilyTests.Y, FamilyTests.Z, FamilyTests.W, FamilyTests.Q, FamilyTests.B1, FamilyTests.B2
        meta = {"schema": "x", "archetypes": [
            {"slug": "boarlock", "name": "Boarlock", "versions": [
                {"deck_id": "v1", "name": "Boarlock", "games": 10, "cards": [{"id": x, "count": 2}, {"id": y, "count": 1}, {"id": z, "count": 1}],
                 "sideboard": {"ETC_080": [{"id": b1, "count": 1}, {"id": b2, "count": 1}]}},
                {"deck_id": "v2", "name": "Boarlock XL", "games": 50, "cards": [{"id": x, "count": 2}, {"id": y, "count": 1}, {"id": w, "count": 1}]}]},
            {"slug": "shadow-priest", "name": "Shadow Priest", "versions": [
                {"deck_id": "v3", "name": "Shadow Priest", "games": 30, "cards": [{"id": x, "count": 2}, {"id": q, "count": 1}]}]},
        ]}
        return write_json(self.tmp / "meta.json", meta)

    @staticmethod
    def play(actor, card, zone="HAND", pick=None):
        return {"actor": actor, "kind": "option" if pick is None else "choice", "block": "PLAY",
                "source": {"player": actor, "zone": zone, "kind": "SPELL", "pos": 1, "card": card} if card else None,
                "target": None, "position": 1 if card else None, "pick": pick, "turn": 2}

    def make_records(self, hand1, hand2, keep=None, extra=()):
        root = self.tmp / "records"
        root.mkdir(exist_ok=True)
        keep = (FamilyTests.X, None) if keep is None else keep
        steps = [FamilyTests.play(1, card) for card in hand1] + [FamilyTests.play(2, card) for card in hand2] + list(extra)
        record = {"format": tb.RECORD_FORMAT, "source": {"session": "s", "game": 1, "start": "t"}, "first_player": 1, "local_player": 1,
                  "players": {"1": {"hero": "HERO_07a", "power": "x", "local": True}, "2": {"hero": "HERO_09", "power": "x", "local": False}},
                  "mulligan": {"1": {"opening": [FamilyTests.X, FamilyTests.Y], "keep": list(keep), "draws": []},
                               "2": {"opening": [FamilyTests.X], "keep": [], "draws": []}},
                  "steps": steps, "final": {}, "result": {"winner": 1}}
        return root, write_json(root / "g-a.json", record)

    def test_plays_and_keeps_match_a_deck_version(self):
        meta = self.make_meta()
        x, y, z, q = self.X, self.Y, self.Z, self.Q
        # p1: 留 X, 打出 X Y Z, 发现选了 TST_301(牌池里的, 不算), 还从场上触发了一步; p2: 打出 X Q。
        extra = (self.play(1, None, zone="PLAY"), {"actor": 1, "kind": "choice", "block": "PLAY", "source": None, "target": None, "position": None,
                                                   "pick": ["TST_301"], "turn": 3})
        root, _ = self.make_records([x, y, z], [x, q], extra=extra)
        replay = tb.load_json(root / "g-a.json")
        self.assertEqual(tb.played_cards(replay, 1), [x, y, z])
        self.assertEqual(tb.played_cards(replay, 2), [x, q])
        decks = tb.load_meta_decks(meta)
        self.assertEqual(sorted(deck["deck_id"] for deck in decks), ["v1", "v2", "v3"])
        self.assertIn(self.B1, decks[0]["cards"])
        bank = {"format": tb.BANK_FORMAT, "records": [
            record("A1", file="g-a.json", family=(None, None), deck_version={"1": None, "2": None}),
            record("A2", polarity="negative", pair="A1", file="g-a.json", family=("Kept", None), deck_version={"1": "mine", "2": None})]}
        rows = tb.annotate_families(bank, records_dir=root, meta=meta)
        self.assertEqual([(r["seat"], r["status"], r["family"], r["deck_id"], r["played"]) for r in rows[:2]],
                         [(1, "matched", "Boarlock", "v1", 3), (2, "matched", "Shadow Priest", "v3", 2)])
        self.assertEqual(bank["records"][0]["deck_family"], {"1": "Boarlock", "2": "Shadow Priest"})
        self.assertEqual(bank["records"][0]["deck_version"], {"1": "v1", "2": "v3"})
        # 填过的家族和版本不动, 空的才补。
        self.assertEqual(bank["records"][1]["deck_family"], {"1": "Kept", "2": "Shadow Priest"})
        self.assertEqual(bank["records"][1]["deck_version"], {"1": "mine", "2": "v3"})
        self.assertEqual(tb.validate_bank(bank, require_all=False), [])

    def test_ties_go_to_the_most_played_version_and_strays_are_tolerated_to_a_tenth(self):
        meta = self.make_meta()
        x, y, z = self.X, self.Y, self.Z
        root, _ = self.make_records([x, y], [x, y])   # 两副 Boarlock 都装得下: 局数多的 v2 胜
        bank = {"format": tb.BANK_FORMAT, "records": [record("A1", file="g-a.json", family=(None, None), deck_version={"1": None, "2": None})]}
        rows = tb.annotate_families(bank, records_dir=root, meta=meta)
        self.assertEqual([(r["seat"], r["family"], r["deck_id"]) for r in rows], [(1, "Boarlock", "v2"), (2, "Boarlock", "v2")])
        ten = [f"TST_8{i:02d}" for i in range(9)] + [x]
        write_json(root / "g-a.json", tb.load_json(root / "g-a.json") | {"steps": [self.play(1, card) for card in ten]})
        decks = tb.load_meta_decks(meta)
        self.assertEqual(tb.match_deck(ten, decks), (None, [c for c in ten if c != x]))
        self.assertEqual(tb.match_deck([x, y, self.B1], decks)[0]["deck_id"], "v1")     # 乐队经理的备牌算在牌表里
        self.assertEqual(tb.match_deck([], decks), (None, []))
        # 四张起容一张不在牌表里的(偷来的、效果生成的); 不足四张一张不容。
        self.assertEqual(tb.match_deck([x, y, z, self.STRAY], decks)[0]["deck_id"], "v1")
        self.assertEqual(tb.match_deck([x, y, self.STRAY], decks), (None, [self.STRAY]))

    def test_tokens_coins_and_reprints(self):
        # 衍生物、附魔、各系列硬币、硬币不是牌库里的牌; 重印版折回原版(牌表写原版)。
        root, _ = self.make_records(["CORE_CFM_790", "JAIL_504t3", "MUDAN_COIN1", "GAME_005", "CS2_101t", "TOY_330t11"], [], keep=("CORE_CFM_790", "EX1_tk28"))
        replay = tb.load_json(root / "g-a.json")
        self.assertEqual(tb.played_cards(replay, 1), ["CFM_790"])
        self.assertEqual((tb._base("VAN_CS2_029"), tb._base("CS2_029"), tb._base("CORE_")), ("CS2_029", "CS2_029", "CORE_"))

    def test_unknown_and_missing_record_leave_the_family_alone(self):
        meta = self.make_meta()
        root, _ = self.make_records([self.X, self.NOPE], [])
        bank = {"format": tb.BANK_FORMAT, "records": [
            record("A1", file="g-a.json", family=(None, None), deck_version={"1": None, "2": None}),
            record("A3", file="g-zz.json", family=(None, None), deck_version={"1": None, "2": None}),
            record("S1", family=(None, None), deck_version={"1": None, "2": None},
                  position={"kind": "synthetic", "file": None, "step": None, "seat": 1, "builder": "state", "params": {}})]}
        rows = tb.annotate_families(bank, records_dir=root, meta=meta)
        self.assertEqual([(r["id"], r["seat"], r["status"], r["missing"]) for r in rows],
                         [("A1", 1, "unknown", [self.NOPE]), ("A1", 2, "no-plays", []), ("A3", 1, "record-missing", []), ("A3", 2, "record-missing", [])])
        self.assertEqual(bank["records"][0]["deck_family"], {"1": None, "2": None})
        self.assertEqual(bank["records"][2]["deck_family"], {"1": None, "2": None})
        self.assertIn(f"A1 p1: unknown family=None deck=None plays=2 missing {self.NOPE}", tb.format_family_report(rows))

    def test_candidates_file_filled_per_candidate(self):
        meta = self.make_meta()
        x, y, z, q = self.X, self.Y, self.Z, self.Q
        root, _ = self.make_records([x, q], [x, y, z])
        candidate = {"file": "g-a.json", "session": "s", "game": 1, "step": 0, "turn": 2, "seat": 1, "phase": "action", "kind": "option", "block": "PLAY",
                     "action": {"source": x, "source_zone": "HAND", "source_pos": 1, "target": None, "target_pos": None, "position": 1, "pick": None, "choice": None, "keep": None},
                     "deck_version": {"1": None, "2": None}, "deck_family": {"1": None, "2": None}, "seed": 1, "aligned": True}
        game = {"file": "g-a.json", "session": "s", "game": 1, "local_player": 1, "winner": 1, "local_won": True,
               "classes": {"1": "MAGE", "2": "PRIEST"}, "steps": 5, "status": "aligned", "first_mismatch_step": None, "candidates": {"1": 1, "2": 1}}
        doc = {"format": tb.CANDIDATES_FORMAT, "store_format": "solostone-replay-store/1", "partial": False, "games": [game],
               "candidates": [candidate, copy.deepcopy(candidate)], "summary": {}}
        rows = tb.annotate_families(doc, records_dir=root, meta=meta)
        self.assertEqual([r["status"] for r in rows], ["matched"] * 4)
        self.assertTrue(all(c["deck_family"] == {"1": "Shadow Priest", "2": "Boarlock"} and c["deck_version"] == {"1": "v3", "2": "v1"} for c in doc["candidates"]))
        self.assertEqual(tb._validate_candidates(doc), [])

    def test_wrong_document_format_rejected(self):
        with self.assertRaisesRegex(tb.BankError, "expected a bank"):
            tb.annotate_families({"format": "other/1"}, meta=self.make_meta())


class CommandLineTests(TmpCase):
    def test_validate_and_report_exit_codes(self):
        bank_path = write_json(self.tmp / "bank.json", full_bank())
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(tb.main(["validate", str(bank_path)]), 0)
        self.assertIn("8 records valid; legal list unfilled in 8", out.getvalue())
        broken = full_bank()
        broken["records"][1]["changes"].append({"field": "x", "from": 1, "to": 2})
        bank_path = write_json(self.tmp / "broken.json", broken)
        err = io.StringIO()
        with contextlib.redirect_stderr(err):
            self.assertEqual(tb.main(["validate", str(bank_path)]), 1)
        self.assertIn("exactly one condition", err.getvalue())
        results_path = write_json(self.tmp / "results.json", results(ReportTests.RUNS))
        report_path = self.tmp / "report.json"
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(tb.main(["report", str(write_json(self.tmp / "bank.json", full_bank())), str(results_path), "--out", str(report_path)]), 0)
        self.assertIn("search  all", out.getvalue())
        rep = tb.load_json(report_path)
        self.assertEqual(rep["format"], tb.REPORT_FORMAT)
        self.assertEqual(rep["by_method"]["search"]["all"]["solved"], {"hit": 3, "of": 3})

    def test_collect_command_writes_file(self):
        root = CollectTests.make_store(self)
        out_path = self.tmp / "candidates.json"
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(tb.main(["collect", str(root), "--out", str(out_path)]), 0)
        self.assertIn('"total": 6', out.getvalue())
        doc = tb.load_json(out_path)
        self.assertEqual(doc["format"], tb.CANDIDATES_FORMAT)
        self.assertFalse(doc["partial"])

    def test_annotate_family_command_fills_in_place_or_to_out(self):
        f = FamilyTests
        meta = f.make_meta(self)
        root, _ = f.make_records(self, [f.X, f.Y, f.Z], [f.X, f.Q])
        bank = {"format": tb.BANK_FORMAT, "records": [
            record("A1", file="g-a.json", family=(None, None), deck_version={"1": None, "2": None}),
            record("A2", polarity="negative", pair="A1", file="g-a.json", family=(None, None), deck_version={"1": None, "2": None})]}
        path = write_json(self.tmp / "bank.json", bank)
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(tb.main(["annotate-family", str(path), "--records", str(root), "--meta", str(meta)]), 0)
        self.assertIn("4 seat(s); family unfilled in 0", out.getvalue())
        filled = tb.load_json(path)
        self.assertEqual(filled["records"][0]["deck_family"], {"1": "Boarlock", "2": "Shadow Priest"})
        self.assertEqual(tb.validate_bank(filled, require_all=False), [])
        # 对不上牌表的座位留着不填: --require-all 返回 1, 结果走 --out, 原文件不动。
        write_json(root / "g-b.json", tb.load_json(root / "g-a.json") | {"steps": [f.play(1, f.NOPE)]})
        bank["records"].append(record("A3", file="g-b.json", family=(None, None), deck_version={"1": None, "2": None}))
        path = write_json(self.tmp / "bank2.json", bank)
        out_path = self.tmp / "out.json"
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(tb.main(["annotate-family", str(path), "--records", str(root), "--meta", str(meta), "--out", str(out_path), "--require-all"]), 1)
        self.assertIn(f"A3 p1: unknown family=None deck=None plays=2 missing {f.NOPE}", out.getvalue())   # 换牌留下的 X 也算亮出的牌
        self.assertIn("6 seat(s); family unfilled in 2", out.getvalue())
        self.assertEqual(tb.load_json(out_path)["records"][2]["deck_family"], {"1": None, "2": None})
        self.assertEqual(tb.load_json(path)["records"][0]["deck_family"], {"1": None, "2": None})


if __name__ == "__main__":
    unittest.main()
