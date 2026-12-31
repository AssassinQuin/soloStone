"""竞技场用合成矩阵验证换座、完赛和晋级条件。"""
import argparse
import sys
from pathlib import Path
from unittest.mock import patch
from league_case import LeagueCase

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from league import arena, arena_rules as rules, matrix_runner as matrix


class Arena(LeagueCase):
    def test_paired_gate(self):
        self.assertAlmostEqual(rules.exact(5, 0), 0.0625)
        self.assertFalse(rules.judge(5, 0, 300, 5)["eligible"])
        self.assertFalse(rules.judge(100, 0, 100, 5)["eligible"])
        self.assertFalse(rules.judge(100, 0, 300, 1)["eligible"])
        self.assertTrue(rules.judge(60, 20, 300, 5)["eligible"])

    def test_complete_swapped_matrix(self):
        root = self.tmp_path
        for name in ("a", "b", "sim"):
            (root / name).write_text(name)
        def simulate(cmd, **kwargs):
            def arg(name):
                return cmd[cmd.index("--" + name) + 1]
            a, b = arg("matrix").split(",")
            self.assertEqual(arg("model2"), str(root / ("b" if arg("model") == str(root / "a") else "a")))
            winner = 1 if arg("model") == str(root / "a") else 2
            with Path(arg("out")).open("w") as f:
                print("key1 key2 seed first winner tied finished error".replace(" ", "\t"), file=f)
                for i in range(int(arg("games"))):
                    print(a, b, int(arg("seed")) + i, 1 + i % 2, winner, 0, 1, "", sep="\t", file=f)
            kwargs["stdout"].write("mcts: 12 searchable decisions, 1 fell back to the first legal action; "
                                   "void simulations 5 (clone 0); internal faults 4 in 1 kinds\n")
            kwargs["stdout"].write("blank plays 0 on 0 cards without behaviour\n")
        with patch.object(matrix.subprocess, "run", side_effect=simulate) as run:
            args = ["--candidate", str(root / "a"), "--champion", str(root / "b"), "--dll", str(root / "sim"),
                    "--out", str(root / "run"), "--games", "2", "--seed", "100"]
            parser = argparse.ArgumentParser()
            arena.configure(parser)
            result = arena.run(parser.parse_args(args))
            self.assertEqual(run.call_count, 30)
            self.assertEqual(arena.review(root / "run"), result)
            self.assertEqual(run.call_count, 30)
            self.assertEqual((result["pairs"], result["win_rate"], result["eligible"]), (30, 1, False))
            self.assertEqual(len(result["decks"]), 5)
            self.assertEqual(result["health"]["fallbacks"], 30)
            self.assertEqual(result["health"]["void"], 150)
            self.assertEqual(result["health"]["faults"], 120)
            self.assertIn("fallbacks", result["blocked"])
            with self.assertRaises(FileExistsError):
                arena.run(parser.parse_args(args))

    def test_indented_neural_summary(self):
        p = self.tmp_path / "neural.log"
        p.write_text("  neural policy: 184 decisions, 0 fell back to the first legal action\n"
                     "blank plays 0 on 0 cards without behaviour\n")
        self.assertEqual(matrix.health(p, False), {"decisions": 184, "fallbacks": 0})

    def test_depth_uses_completed_simulations(self):
        p = self.tmp_path / "depth.log"
        p.write_text("mcts: 3 searchable decisions, 0 fell back, void simulations 0, refused leaves 2, overflow decisions 0, internal faults 0\n"
                     "search depth: 6 completed, 16 steps, max 5, turn+1 4, turn+2 3, turn+4 1\n"
                     "blank plays 0 on 0 cards without behaviour\n")
        stats = matrix.health(p, True)
        result = rules.assess(rules.Schedule(("a",), 2, 1), lambda *_: ([1, 2], stats))
        self.assertEqual(result["health"]["max_steps"], 5)
        self.assertEqual(result["health"]["completed"], 12)
        self.assertEqual(result["depth"]["turn2"], .5)
        self.assertEqual(result["refused_share"], 1 / 3)
        stats["refused_leaves"] = 6
        refused = rules.assess(rules.Schedule(("a",), 2, 1), lambda *_: ([1, 2], stats))
        self.assertIn("all leaves refused", refused["blocked"])

    def test_bad_rows_block_report(self):
        p = self.tmp_path / "bad.tsv"
        for row in ("a b 10 1 1 0 0 ", "a b 10 1 0 1 1 ", "a b 10 2 1 0 1 ", "a c 10 1 1 0 1 ",
                    "a b 10 1 1 0 1 \na b 10 1 1 0 1 ", ""):
            p.write_text(("key1 key2 seed first winner tied finished error\n" + row).replace(" ", "\t"))
            with self.assertRaises(ValueError):
                matrix.read_games(p, "a", "b", 10, 1)
