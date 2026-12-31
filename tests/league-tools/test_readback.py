"""readback.py 的测试：格式 5 样本文件的读回与对账（不变值⑪）。

文件夹具在测试里照 sim/league/Samples.cs 的 SampleWriter 布局用字节拼出来（小文件，不入库）。
"""
import contextlib
import io
import math
import struct
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league.train import readback  # noqa: E402

MAGIC = b"LSAMPLE5"
WIDTH = 16
PROFILE_LEN = 52
FIXED_ROWS = 18
ACTIVATION_ROWS = 1
STATS = 8


def _string(text: str) -> bytes:
    """.NET BinaryWriter.Write(string)：7 位编码的字节长度加 UTF-8 内容。"""
    raw = text.encode("utf-8")
    length = len(raw)
    prefix = bytearray()
    while length >= 0x80:
        prefix.append((length & 0x7F) | 0x80)
        length >>= 7
    prefix.append(length)
    return bytes(prefix) + raw


def decision(step, seat, turn, kind, label, *, phase=2, value=float("nan"), hand=3, mine=1,
             theirs=2, counts=4, actions=2, visits=None, rollouts=0, roll=(0, 0, 0, 0),
             rows_declared=None, actions_declared=None, q=(0, 0, 0, 0, 0, 0, 0, 0)):
    """一个决定字典；各段行数由 hand/mine/theirs/counts 推出来，和 Samples.cs 一样。q 是格式 5 的质量块
    （q_flags、attempts、completed、refused、voided、fault、dead、unindexed），缺省全 0（非搜索座位）。"""
    return dict(step=step, seat=seat, turn=turn, kind=kind, label=label, phase=phase, value=value,
                hand=hand, mine=mine, theirs=theirs, counts=counts, actions=actions, visits=visits,
                rollouts=rollouts, roll=roll, rows_declared=rows_declared,
                actions_declared=actions_declared, q=q)


def _decision_bytes(d):
    hand, mine, theirs, counts, actions = d["hand"], d["mine"], d["theirs"], d["counts"], d["actions"]
    rows = FIXED_ROWS + ACTIVATION_ROWS + hand + mine + theirs + counts
    out = struct.pack("<6if6i", d["step"], d["seat"], d["turn"], d["kind"], d["label"], d["phase"],
                      d["value"], hand, mine, theirs, counts, actions, d["rollouts"])
    out += struct.pack("<I7i", *d["q"])                                   # 格式 5 的质量块：8 个 int
    out += struct.pack("<i", rows if d["rows_declared"] is None else d["rows_declared"])
    out += struct.pack(f"<{rows}i", *range(rows))                       # 卡
    out += struct.pack(f"<{rows}i", *[-1] * rows)                       # 第二张卡
    out += struct.pack(f"<{rows}i", *[-1] * rows)                       # 原型序号
    out += struct.pack(f"<{rows * WIDTH}h", *([0] * (rows * WIDTH)))    # 16 个数
    out += struct.pack("<i", actions if d["actions_declared"] is None else d["actions_declared"])
    out += struct.pack(f"<{actions}i", *range(actions)) if actions else b""
    out += struct.pack(f"<{actions}i", *[-1] * actions) if actions else b""
    if actions:
        out += struct.pack(f"<{actions * WIDTH}h", *([0] * (actions * WIDTH)))
    if d["label"] == -2:
        visits = d["visits"]
        assert visits is not None
        out += struct.pack("<i", len(visits))
        if visits:
            out += struct.pack(f"<{len(visits)}i", *visits)
    if d["rollouts"] > 0:
        out += struct.pack("<4i", *d["roll"])
    return out


def build(games, *, trailer=None, tag="readback-test", vocab=("CARD_A", "CARD_B")):
    """照格式 5 拼一个文件。games 是每局的字典：finished/winner/turns/seed/first/decisions，
    可选的 steps 覆盖（造头尾对不上）、mine_profile/stats/mine_deck/their_deck/trace。
    trailer 给了就覆盖文件尾里对应的字段（用来造坏文件尾）。"""
    out = bytearray(MAGIC)
    out += struct.pack("<ii", WIDTH, len(vocab))
    for name in vocab:
        out += _string(name)
    out += struct.pack("<i", 1)                                         # 原型词表一条
    out += _string("Arch A") + _string("Warlock") + struct.pack("<i", 10000)
    out += struct.pack(f"<{PROFILE_LEN}h", *range(PROFILE_LEN))
    out += _string(tag)

    for index, game in enumerate(games):
        decisions = game["decisions"]
        out += struct.pack("<7i", index, game.get("finished", 1), game.get("winner", 1),
                           game.get("turns", 10), game.get("steps", len(decisions)),
                           game.get("mine_arch", 0), game.get("their_arch", 0))
        out += struct.pack(f"<{PROFILE_LEN}h", *game.get("mine_profile", [0] * PROFILE_LEN))
        out += struct.pack(f"<{STATS}i", *game.get("stats", [0] * STATS))
        out += struct.pack("<2i", game.get("seed", index + 1), game.get("first", 1))
        out += _string(game.get("mine_deck", "deck-mine"))
        out += _string(game.get("their_deck", "deck-theirs"))
        trace = game.get("trace", [])
        out += struct.pack("<i", len(trace))
        for card, copies in trace:
            out += struct.pack("<2i", card, copies)
        out += struct.pack("<i", len(decisions))
        for d in decisions:
            out += _decision_bytes(d)

    counted = [d for game in games for d in game["decisions"]]
    run = {
        "games_unfinished": sum(1 for game in games if game.get("finished", 1) == 0),
        "games_crashed": 0,
        "games": len(games),
        "decisions": len(counted),
        "rollouts": sum(d["rollouts"] for d in counted),
        "rollout_crashed": sum(d["roll"][2] for d in counted if d["rollouts"] > 0),
        "rollout_unfinished": sum(d["roll"][3] for d in counted if d["rollouts"] > 0),
        "game_ms": 123,
        "label_ms": 45,
    }
    run.update(trailer or {})
    out += struct.pack("<i", -1)
    out += struct.pack("<7i", *(run[name] for name in readback.TRAILER_FIELDS[:7]))
    out += struct.pack("<2q", run["game_ms"], run["label_ms"])
    return bytes(out)


def sample_games():
    """四局：赢（结果格 1）、平（0.5）、没打完（没有结果格）、输（0）。"""
    won = dict(finished=1, winner=1, turns=10, seed=11, first=1, trace=[(1, 2), (5, 1)], decisions=[
        decision(0, 1, 0, 0, 7, phase=1, hand=3, mine=0, theirs=0, counts=0, actions=0),
        decision(1, 1, 4, 1, 0, actions=2),
        decision(2, 1, 5, 1, 1, actions=3, rollouts=4, roll=(2, 1, 0, 0)),
    ])
    draw = dict(finished=1, winner=0, turns=30, seed=12, first=2, decisions=[
        decision(0, 2, 10, 1, -2, actions=2, visits=[4, 1], q=(0, 5, 5, 0, 0, 0, 0, 0)),   # 搜索座位：5 次尝试全部回传
    ])
    unfinished = dict(finished=0, winner=0, turns=20, seed=13, first=1, decisions=[
        decision(0, 2, 3, 1, 0, actions=1),
    ])
    lost = dict(finished=1, winner=2, turns=8, seed=14, first=2, decisions=[
        decision(0, 1, 2, 1, 1, actions=2),
    ])
    return [won, draw, unfinished, lost]


class TestReadback(unittest.TestCase):
    def test_parses_counts_rows_and_outcomes(self):
        data = build(sample_games())
        result = readback.parse(data, "made.ls5")
        self.assertTrue(result.ok, result.mismatches)
        self.assertEqual(result.mismatches, [])
        self.assertEqual(result.width, 16)
        self.assertEqual(result.vocab, ["CARD_A", "CARD_B"])
        self.assertEqual(result.archetypes, ["Arch A"])
        self.assertEqual(result.tag, "readback-test")
        self.assertEqual(result.game_count, 4)
        self.assertEqual(result.decision_count, 6)
        self.assertEqual(result.per_game_decisions, [3, 1, 1, 1])
        # 状态行：换牌 18+1+3=22，其余五个默认决定各 18+1+3+1+2+4=29；动作行 0+2+3+2+1+2=10。
        self.assertEqual(result.rows, 22 + 5 * 29)
        self.assertEqual(result.action_rows, 10)
        self.assertEqual(result.games[0].rows, 22 + 29 + 29)
        self.assertEqual(result.games[0].trace, [(1, 2), (5, 1)])
        self.assertEqual(result.outcome_cells, [1.0, 1.0, 1.0, 0.5, 0.0])
        self.assertEqual(result.outcome_values, [0.0, 0.5, 1.0])
        self.assertTrue(set(result.outcome_values) <= {0.0, 0.5, 1.0})
        self.assertIsNone(result.games[2].decisions[0].outcome)

        visits = result.games[1].decisions[0]
        self.assertEqual(visits.label, -2)
        self.assertEqual(visits.visits, [4, 1])
        self.assertFalse(visits.labelled)
        labelled = result.games[0].decisions[2]
        self.assertTrue(labelled.labelled and labelled.label_valid)
        self.assertEqual((labelled.rollouts, labelled.finish, labelled.threat, labelled.crash,
                          labelled.unfinished), (4, 2, 1, 0, 0))
        self.assertEqual(result.trailer["games"], 4)
        self.assertEqual(result.trailer["decisions"], 6)
        self.assertEqual(result.trailer["games_unfinished"], 1)
        self.assertEqual(result.trailer["rollouts"], 4)
        self.assertEqual(result.trailer["game_ms"], 123)
        self.assertEqual(result.trailer["label_ms"], 45)

    def test_bad_trailer_counts_are_mismatches(self):
        data = build(sample_games(), trailer={"games": 9, "decisions": 77, "games_unfinished": 5,
                                               "rollouts": 3, "rollout_crashed": 2})
        result = readback.parse(data, "bad.ls5")
        self.assertFalse(result.ok)
        joined = "\n".join(result.mismatches)
        self.assertIn("trailer says games 9", joined)
        self.assertIn("the file holds 4", joined)
        self.assertIn("trailer says decisions 77", joined)
        self.assertIn("the file holds 6", joined)
        self.assertIn("trailer says games_unfinished 5", joined)
        self.assertIn("trailer says rollouts 3", joined)
        self.assertIn("trailer says rollout_crashed 2", joined)

    def test_steps_mismatch_and_bad_winner_are_mismatches(self):
        games = sample_games()
        games[0]["steps"] = 7
        games[3]["winner"] = 9
        result = readback.parse(build(games), "mismatch.ls5")
        self.assertFalse(result.ok)
        joined = "\n".join(result.mismatches)
        self.assertIn("game 0: the block says 7 steps and holds 3 decisions", joined)
        self.assertIn("game 3: winner 9 is not 0, 1 or 2", joined)

    def test_structural_errors_raise_format_error(self):
        good = build(sample_games())
        # 旧格式魔数
        with self.assertRaises(readback.FormatError):
            readback.parse(b"LSAMPLE3" + good[8:])
        # 文件尾被截断
        with self.assertRaises(readback.FormatError):
            readback.parse(good[:-3])
        # 状态行块的行数和头对不上
        games = sample_games()
        games[0]["decisions"][1]["rows_declared"] = 99
        with self.assertRaises(readback.FormatError) as caught:
            readback.parse(build(games))
        self.assertIn("state block says 99 rows", str(caught.exception))
        # 动作块的行数和头对不上
        games = sample_games()
        games[0]["decisions"][1]["actions_declared"] = 9
        with self.assertRaises(readback.FormatError) as caught:
            readback.parse(build(games))
        self.assertIn("action block says 9", str(caught.exception))
        # 四条往后模拟结果加起来超过 rollouts
        games = sample_games()
        games[0]["decisions"][2]["roll"] = (3, 2, 0, 0)
        with self.assertRaises(readback.FormatError) as caught:
            readback.parse(build(games))
        self.assertIn("add up past the 4 rollouts", str(caught.exception))

    def test_written_file_roundtrip_and_cli_exit_codes(self):
        with tempfile.TemporaryDirectory() as tmp:
            good_path = Path(tmp) / "good.ls5"
            good_path.write_bytes(build(sample_games()))
            result = readback.readback(good_path)
            self.assertTrue(result.ok, result.mismatches)
            self.assertEqual(result.decision_count, 6)

            out, err = io.StringIO(), io.StringIO()
            with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
                code = readback.main([str(good_path)])
            self.assertEqual(code, 0)
            self.assertIn("4 game(s), 6 decision(s)", out.getvalue())
            self.assertEqual(err.getvalue(), "")

            bad_path = Path(tmp) / "bad.ls5"
            bad_path.write_bytes(build(sample_games(), trailer={"decisions": 1}))
            out, err = io.StringIO(), io.StringIO()
            with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
                code = readback.main([str(bad_path)])
            self.assertEqual(code, 1)
            self.assertIn("error:", err.getvalue())
            self.assertIn("trailer says decisions 1", err.getvalue())

            broken_path = Path(tmp) / "broken.ls5"
            broken_path.write_bytes(build(sample_games())[:-5])
            out, err = io.StringIO(), io.StringIO()
            with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
                code = readback.main([str(broken_path)])
            self.assertEqual(code, 2)
            self.assertIn("error:", err.getvalue())

    def test_float_value_and_nan_survive(self):
        games = sample_games()
        games[0]["decisions"][0]["value"] = 0.25
        result = readback.parse(build(games), "values.ls5")
        self.assertAlmostEqual(result.games[0].decisions[0].value, 0.25, places=6)
        self.assertTrue(math.isnan(result.games[0].decisions[1].value))

    def test_quality_block_structure_errors_raise_format_error(self):
        """守恒、非负、已知旗标位是结构错误，和对不上文件尾一样让 readback 以退出码 2 收场。"""
        def draw(q):
            games = sample_games()
            games[1]["decisions"][0]["q"] = q
            return build(games)

        with self.assertRaises(readback.FormatError) as caught:
            readback.parse(draw((0, 6, 5, 0, 0, 0, 0, 0)), "bad.ls5")
        self.assertIn("does not add up (6 attempts, 5 completed, 0 refused, 0 dead, 0 voided)", str(caught.exception))
        with self.assertRaises(readback.FormatError) as caught:
            readback.parse(draw((0, -1, -1, 0, 0, 0, 0, 0)), "bad.ls5")
        self.assertIn("a quality-block count is negative", str(caught.exception))
        with self.assertRaises(readback.FormatError) as caught:
            readback.parse(draw((1 << 30, 0, 0, 0, 0, 0, 0, 0)), "bad.ls5")
        self.assertIn("q_flags 1073741824 carries bits outside the known flag set", str(caught.exception))

    def test_quality_block_flags_and_counts_are_reconciled(self):
        """旗标和计数要互相印证：拒答旗标 ⇔ refused > 0、填充旗标 ⇒ dead > 0、词表旗标 ⇔ unindexed > 0，
        没有尝试的普通决定不带搜索出口旗标；-2 决定的访问数和回传数对不上是对账不通过。"""
        def draw(q, visits=(4, 1), tag="readback-test", mulligan=None):
            games = sample_games()
            games[1]["decisions"][0].update(q=q, visits=list(visits))
            if mulligan is not None:
                games[0]["decisions"][0]["q"] = mulligan
            return build(games, tag=tag)

        searched = readback.parse(draw((0, 5, 5, 0, 0, 0, 0, 0)), "plain.ls5").games[1].decisions[0]
        self.assertEqual((searched.q_flags, searched.q_attempts, searched.q_completed, searched.q_refused,
                          searched.q_voided, searched.q_fault, searched.q_dead, searched.q_unindexed),
                         (0, 5, 5, 0, 0, 0, 0, 0))
        self.assertFalse(searched.refused)

        # 四类拒答各自守恒的样本：② 拒答叶 3 次不回传、③ 死路 1 次不回传、④ 作废 2 次、全部拒答回退（completed 0）
        clean = [
            ((readback.Q_REFUSED_LEAF, 8, 5, 3, 0, 0, 0, 0), (4, 1)),
            ((readback.Q_DEAD_END | readback.Q_TRUNCATED, 7, 5, 0, 0, 0, 2, 0), (4, 1)),
            ((readback.Q_ILLEGAL, 7, 5, 0, 2, 0, 0, 0), (4, 1)),
            ((readback.Q_FALLBACK | readback.Q_REFUSED_LEAF, 8, 0, 8, 0, 0, 0, 0), (0, 0)),
            ((readback.Q_VOCAB_MISSING, 0, 0, 0, 0, 0, 0, 1), (0, 0)),
            ((readback.Q_UNIFORM_PRIOR | readback.Q_KEEP_ALL, 5, 5, 0, 0, 0, 0, 0), (4, 1)),
        ]
        for q, visits in clean:
            result = readback.parse(draw(q, visits), "clean.ls5")
            self.assertEqual(result.mismatches, [], (q, result.mismatches))
        refused = readback.parse(draw(clean[0][0], clean[0][1]), "refused.ls5").games[1].decisions[0]
        self.assertTrue(refused.refused)

        bad = [
            ((readback.Q_REFUSED_LEAF, 5, 5, 0, 0, 0, 0, 0), (4, 1),
             "the refused-leaf flag and the refused count disagree (flags 4, refused 0)"),
            ((0, 6, 5, 1, 0, 0, 0, 0), (4, 1),
             "the refused-leaf flag and the refused count disagree (flags 0, refused 1)"),
            ((readback.Q_DEAD_END, 5, 5, 0, 0, 0, 0, 0), (4, 1),
             "a padding flag is set with no dead-end or truncated slot (flags 8)"),
            ((readback.Q_VOCAB_MISSING, 0, 0, 0, 0, 0, 0, 0), (0, 0),
             "the vocabulary flag and the unindexed count disagree (flags 1, unindexed 0)"),
            ((0, 0, 0, 0, 0, 0, 0, 1), (0, 0),
             "the vocabulary flag and the unindexed count disagree (flags 0, unindexed 1)"),
            ((readback.Q_UNSEEN_ROOT, 0, 0, 0, 0, 0, 0, 0), (0, 0),
             "a decision without search attempts carries a search outcome flag (2)"),
            ((0, 5, 0, 5, 0, 0, 0, 0), (4, 1),
             "the search completed nothing but the visit counts are not all zero"),
            ((0, 5, 5, 0, 0, 0, 0, 0), (0, 0),
             "the search completed 5 simulations but every visit count is 0"),
            ((0, 5, 5, 0, 0, 0, 0, 0), (3, 1),
             "the visit counts add up to 4, the quality block completed 5"),
        ]
        for q, visits, message in bad:
            result = readback.parse(draw(q, visits), "bad.ls5")
            self.assertFalse(result.ok, q)
            self.assertIn(f"game 1, decision 0: {message}", result.mismatches, q)
        # 换牌不搜索：换牌头的全留旗标（KeepForMulligan）不算搜索出口
        keep = (readback.Q_KEEP_ALL | readback.Q_UNSEEN_ROOT, 0, 0, 0, 0, 0, 0, 0)
        self.assertEqual(readback.parse(draw((0, 5, 5, 0, 0, 0, 0, 0), mulligan=keep), "keep.ls5").mismatches, [])

    def test_gumbel_tag_switches_the_visit_equality_off(self):
        """Gumbel 开着时 -2 决定的 visits 是改进策略的量化计数，和回传数没有等式；说明里没有 gumbel=1 才核相等。"""
        games = sample_games()
        games[1]["decisions"][0]["visits"] = [300, 100]
        gumbel = readback.parse(build(games, tag="train-round; gumbel=1"), "gumbel.ls5")
        self.assertEqual(gumbel.mismatches, [])
        raw = readback.parse(build(games), "raw.ls5")
        self.assertEqual(raw.mismatches, ["game 1, decision 0: the visit counts add up to 400, the quality block completed 5"])

    def test_format_4_is_refused_with_the_resample_remedy(self):
        good = build(sample_games())
        with self.assertRaises(readback.FormatError) as caught:
            readback.parse(b"LSAMPLE4" + good[8:], "old.ls4")
        message = str(caught.exception)
        self.assertIn("solostone-samples/4", message)
        self.assertIn("resample with the current simulator", message)
        with self.assertRaises(readback.FormatError) as caught:
            readback.parse(b"LSAMPLE3" + good[8:], "older.ls3")
        self.assertIn("no longer read", str(caught.exception))
        self.assertNotIn("resample", str(caught.exception))


if __name__ == "__main__":
    unittest.main()
