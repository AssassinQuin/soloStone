"""trace_metrics 口径测试：合成 mini trace 验证 空过/空费/blunder/stall/汇总 逐字段（防 gate 三数口径漂移）。"""
import json
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "..", "tools", "league"))
import trace_metrics  # noqa: E402


def state(p1_mana=0, p2_mana=0):
    return (f"P1 30/0/0 m{p1_mana}/10 h5 d25 s0 w- []  "
            f"P2 30/0/0 m{p2_mana}/10 h5 d25 s0 w- []")


def write_trace(path, *, turns=3, opp_blunder=True, stall_run=0):
    """合成一局：线=1 号位（line-foo），对手=2 号位（mcts）。
    前 stall_run 个回合双方只 END_TURN（构造 stall run）；之后每回合双方各出一张牌再结束。"""
    step = 0
    lines = [
        "# deck1 D1 line-foo Foo",
        "# deck2 D2 mcts-bar Bar",
        "# seed 123, first player 1, line-foo vs mcts-bar",
    ]
    t = 1
    while t <= turns:
        if t <= stall_run:
            for seat in (1, 2):
                step += 1
                lines.append(f"{step} {t} {seat} END_TURN - -  " + state())
            t += 1
            continue
        step += 1
        lines.append(f"{step} {t} 1 PLAY_CARD CS2_023 -  " + state(p1_mana=0))
        step += 1
        lines.append(f"{step} {t} 1 END_TURN - -  " + state(p1_mana=0))
        if t == turns and opp_blunder:
            # 对手最后一回合：选了估值 0.1 的动作，备选最优 0.5 → blunder
            lines.append(f"# decision 1, turn {t}, seat 2, 64 simulations, root visits 64, root value 0.10, chose #2")
            lines.append("#   #1 30 PLAY_CARD EX1_010 -  visits 30, prior 0.4, value 0.50")
            lines.append("#   #2 20 PLAY_CARD CS2_022 -  visits 20, prior 0.3, value 0.10")
        step += 1
        lines.append(f"{step} {t} 2 PLAY_CARD CS2_022 -  " + state(p2_mana=2))
        step += 1
        lines.append(f"{step} {t} 2 END_TURN - -  " + state(p2_mana=2))
        t += 1
    lines.append(f"# result: LOSS, winner 1, tied 0, turns {turns}, actions {step}")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


class TraceMetricsTest(unittest.TestCase):
    def test_basic_metrics(self):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "a1-b2-1000-1.log")
            write_trace(p, turns=3, opp_blunder=True, stall_run=0)
            m = trace_metrics.game_metrics(p)
            self.assertEqual(m["line_seat"], 1)
            self.assertEqual(m["opp_seat"], 2)
            self.assertTrue(m["line_won"])
            self.assertEqual(m["turns"], 3)
            self.assertEqual(m["opp_blunders"], 1)
            self.assertEqual(m["opp_decisions_scored"], 1)
            self.assertAlmostEqual(m["blunder_ratio"], 1.0)
            self.assertEqual(m["opp_empty_passes"], 0)
            self.assertEqual(m["opp_unspent_total"], 6)  # 每回合 END_TURN 剩 2 费 × 3 回合
            self.assertFalse(m["stall"])

    def test_empty_pass_and_stall_run(self):
        with tempfile.TemporaryDirectory() as d:
            # 10 回合：前 9 回合双方只 END_TURN（run≥10 需 10 个回合，这里 9 个不触发 run 闸），
            # 但双方空过合计 18 > 15 → stall=True（总空过闸）
            p = os.path.join(d, "a1-b2-1001-1.log")
            write_trace(p, turns=10, opp_blunder=False, stall_run=9)
            m = trace_metrics.game_metrics(p)
            self.assertTrue(m["stall"])
            self.assertEqual(m["opp_empty_passes"], 9)
            self.assertGreaterEqual(m["stall_best_run"], 9)
            s = trace_metrics.summary([m])
            self.assertEqual(s["stall_games"], 1)
            self.assertEqual(s["wins_clean"], 0)  # 胜局但 stall → 剔除

    def test_no_stall_normal_game(self):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "a1-b2-1002-2.log")
            write_trace(p, turns=5, opp_blunder=True, stall_run=0)
            m = trace_metrics.game_metrics(p)
            self.assertFalse(m["stall"])
            s = trace_metrics.summary([m])
            self.assertEqual(s["games"], 1)
            self.assertEqual(s["wins"], 1)
            self.assertEqual(s["wins_clean"], 1)
            self.assertEqual(s["stall_games"], 0)
            self.assertAlmostEqual(s["blunder_ratio_avg"], 1.0)
            self.assertEqual(s["opp_unspent_total_avg"], 10.0)  # 5 回合 × 每回合剩 2 费

    def test_cli_json(self):
        import contextlib
        import io
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "a1-b2-1003-1.log")
            write_trace(p, turns=2, opp_blunder=True, stall_run=0)
            buf = io.StringIO()
            with contextlib.redirect_stdout(buf):
                rc = trace_metrics.main([p])
            self.assertEqual(rc, 0)
            rows = [json.loads(l) for l in buf.getvalue().strip().splitlines()]
            self.assertEqual(len(rows), 2)
            self.assertIn("summary", rows[1])


if __name__ == "__main__":
    unittest.main()
