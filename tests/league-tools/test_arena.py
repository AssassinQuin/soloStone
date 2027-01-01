"""竞技场用合成矩阵验证换座、完赛、平局计分和晋级条件。"""
import argparse
import subprocess
import sys
from pathlib import Path
from unittest.mock import patch
from league_case import LeagueCase

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from league import arena, arena_rules as rules, matrix_runner as matrix

# matrix 落盘的真实列序（sim/league/Program.cs），平局回归按它合成行。
HEADER = ("key1", "key2", "deck1", "deck2", "archetype1", "archetype2", "seed", "first", "winner",
          "tied", "finished", "turns", "actions", "health1", "health2", "error", "trace")
SHADOW = "953d43b55ac7"


class Arena(LeagueCase):
    @staticmethod
    def write_matrix(path, rows):
        with path.open("w", encoding="utf-8") as stream:
            print("\t".join(HEADER), file=stream)
            for row in rows:
                print("\t".join(str(cell) for cell in row), file=stream)

    @staticmethod
    def mirror(seed, first, winner, tied, health1=20, health2=15):
        """暗牧镜像（953d43b55ac7）的一行；9734006 的平局形态是 winner=0、tied=1、生命 -1/-3。"""
        return (SHADOW, SHADOW, 95355, 95355, "shadow", "shadow", seed, first, winner, tied,
                1, 34, 210, health1, health2, "", f"{seed}-{first}.log")

    @staticmethod
    def assess_two(left, right):
        def results(a, b, seed, seat):
            return (left if seat == 1 else right), [], {}
        return rules.assess(rules.Schedule(("d",), 2, 100), results)

    def resume_fixture(self):
        root = self.tmp_path
        for name in ("a", "b", "sim"):
            (root / name).write_text(name)

        def simulate(cmd, **kwargs):
            def arg(name):
                return cmd[cmd.index("--" + name) + 1]

            a, b = arg("matrix").split(",")
            winner = 1 if arg("model") == str(root / "a") else 2
            rows = []
            for i in range(int(arg("games"))):
                row = self.mirror(int(arg("seed")) + i, 1 + i % 2, winner, 0)
                rows.append((a, b, *row[2:]))
            self.write_matrix(Path(arg("out")), rows)
            kwargs["stdout"].write("mcts: 12 searchable decisions, 0 fell back, void simulations 0, internal faults 0\n"
                                  "blank plays 0 on 0 cards without behaviour\n")

        parser = argparse.ArgumentParser()
        arena.configure(parser)
        args = parser.parse_args(["--candidate", str(root / "a"), "--champion", str(root / "b"), "--dll", str(root / "sim"),
                                  "--out", str(root / "old"), "--decks", "one", "two", "--games", "2", "--seed", "100"])
        return args, simulate

    def test_paired_gate(self):
        self.assertAlmostEqual(rules.exact(5, 0), 0.0625)
        self.assertFalse(rules.judge(5, 0, 300, 5, 0, 305)["eligible"])
        self.assertFalse(rules.judge(100, 0, 100, 5, 0, 200)["eligible"])
        self.assertFalse(rules.judge(100, 0, 300, 1, 0, 400)["eligible"])
        self.assertTrue(rules.judge(60, 20, 300, 5, 0, 340)["eligible"])
        tie = rules.judge(80, 0, 300, 5, 10, 385)  # 一胜一平也提供方向，平分只补胜率
        self.assertEqual((tie["win_rate"], tie["sign_games"], tie["champion_points"]),
                         (385 / 600, 80, 215.0))
        self.assertTrue(tie["eligible"])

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

    def test_tie_completes_the_schedule(self):
        root = self.tmp_path
        for name in ("a", "b", "sim"):
            (root / name).write_text(name)
        def simulate(cmd, **kwargs):
            def arg(name):
                return cmd[cmd.index("--" + name) + 1]
            a, b = arg("matrix").split(",")
            winner = 1 if arg("model") == str(root / "a") else 2
            with Path(arg("out")).open("w") as stream:
                print("\t".join(HEADER), file=stream)
                for i in range(int(arg("games"))):
                    cells = [a, b, "1", "2", "x", "y", int(arg("seed")) + i, 1 + i % 2]
                    if i % 2:
                        cells += [winner, 0, 1, 30, 150, 20, 15, "", ""]
                    else:
                        cells += [0, 1, 1, 30, 150, -1, -3, "", ""]  # 9734006 的平局形态
                    print("\t".join(str(cell) for cell in cells), file=stream)
            kwargs["stdout"].write("mcts: 12 searchable decisions, 0 fell back; "
                                   "void simulations 0 (clone 0); internal faults 0 in 1 kinds\n")
            kwargs["stdout"].write("blank plays 0 on 0 cards without behaviour\n")
        with patch.object(matrix.subprocess, "run", side_effect=simulate) as run:
            args = ["--candidate", str(root / "a"), "--champion", str(root / "b"), "--dll", str(root / "sim"),
                    "--out", str(root / "run"), "--games", "2", "--seed", "9734006"]
            parser = argparse.ArgumentParser()
            arena.configure(parser)
            result = arena.run(parser.parse_args(args))
            self.assertEqual(run.call_count, 30)
            self.assertEqual(arena.review(root / "run"), result)
            self.assertEqual((result["pairs"], result["sweeps"], result["swept"], result["split"],
                              result["ties"]), (30, 15, 0, 15, 30))
            self.assertEqual((result["candidate_points"], result["champion_points"]), (45.0, 15.0))
            self.assertEqual((result["rate_games"], result["sign_games"], result["win_rate"]), (60, 15, .75))
            self.assertEqual((result["problems"], result["blocked"]), ([], ["insufficient evidence"]))
            matchup = result["matchups"][0]
            self.assertEqual((matchup["sweeps"], matchup["split"], matchup["incomplete"], matchup["ties"]),
                             (1, 1, 0, 2))
            self.assertEqual((matchup["candidate_points"], matchup["champion_points"]), (3.0, 1.0))

    def test_completed_tie_scores_half_and_continues(self):
        p = self.tmp_path / "9734006-candidate1.tsv"
        self.write_matrix(p, [self.mirror(9734006, 1, 0, 1, -1, -3), self.mirror(9734007, 2, 1, 0)])
        self.assertEqual(matrix.read_games(p, SHADOW, SHADOW, 9734006, 2), ([0, 1], []))

    def test_record_defects_are_reported_not_fatal(self):
        p = self.tmp_path / "matrix.tsv"
        good = [self.mirror(10, 1, 1, 0), self.mirror(11, 2, 2, 0)]
        self.write_matrix(p, good)
        self.assertEqual(matrix.read_games(p, SHADOW, SHADOW, 10, 2), ([1, 2], []))

        def broken(index, value, row=0):
            cells = list(good[row])
            cells[index] = value
            return cells

        for cells in (broken(10, 0),          # 未完
                      broken(15, "boom"),     # error 列非空
                      broken(7, 2),           # 错先手
                      broken(1, "other"),     # 对阵键不符
                      broken(9, 1)):          # winner 与 tied 矛盾
            self.write_matrix(p, [cells, good[1]])
            rows, problems = matrix.read_games(p, SHADOW, SHADOW, 10, 2)
            self.assertEqual((rows, len(problems)), ([None, 2], 2))
        self.write_matrix(p, good + [good[0]])  # 重号
        rows, problems = matrix.read_games(p, SHADOW, SHADOW, 10, 2)
        self.assertEqual((rows, len(problems)), ([1, 2], 1))
        self.write_matrix(p, good[:1])  # 缺局
        rows, problems = matrix.read_games(p, SHADOW, SHADOW, 10, 2)
        self.assertEqual((rows, len(problems)), ([1, None], 1))

    def test_pair_directions(self):
        tie = self.assess_two([0, 0], [0, 0])  # 双平：等分，只进胜率
        self.assertEqual((tie["sweeps"], tie["swept"], tie["split"], tie["sign_games"]), (0, 0, 2, 0))
        self.assertEqual((tie["ties"], tie["candidate_points"], tie["champion_points"]), (4, 2.0, 2.0))
        self.assertEqual((tie["rate_games"], tie["win_rate"], tie["p"]), (4, .5, 1.0))
        self.assertEqual(tie["decks"]["d"], dict(candidate=.5, champion=.5, games=4))
        win = self.assess_two([1, 1], [2, 0])  # 胜平：总分 1.5 记正
        self.assertEqual((win["sweeps"], win["split"], win["ties"], win["sign_games"]), (2, 0, 1, 2))
        self.assertEqual((win["candidate_points"], win["win_rate"], win["p"]), (3.5, .875, .5))
        loss = self.assess_two([2, 2], [1, 0])  # 负平：总分 0.5 记负
        self.assertEqual((loss["swept"], loss["split"], loss["candidate_points"], loss["win_rate"]),
                         (2, 0, 0.5, .125))
        swap = self.assess_two([0, 0], [2, 2])  # 座次互换的胜平，方向不变
        self.assertEqual((swap["sweeps"], swap["ties"], swap["candidate_points"]), (2, 2, 3.0))

    def test_missing_game_scores_complete_pairs_only(self):
        result = self.assess_two([1, None], [2, 2])
        self.assertEqual((result["pairs"], result["sweeps"], result["rate_games"], result["candidate_points"]),
                         (1, 1, 2, 2.0))
        self.assertEqual(result["matchups"][0]["incomplete"], 1)
        self.assertEqual(result["decks"]["d"], dict(candidate=1., champion=0., games=2))
        self.assertIn("incomplete records", result["blocked"])
        self.assertFalse(result["eligible"])
        empty = self.assess_two([None, None], [2, 2])
        self.assertEqual((empty["pairs"], empty["rate_games"], empty["win_rate"]), (0, 0, .5))
        self.assertEqual(empty["blocked"], ["incomplete records", "insufficient evidence"])
        self.assertEqual(empty["decks"]["d"]["games"], 0)

    def test_model_change_mid_run_still_aborts(self):
        root = self.tmp_path
        for name in ("a", "b", "sim"):
            (root / name).write_text(name)
        def simulate(cmd, **kwargs):
            (root / "a").write_text("mutated")  # 运行中动模型：指纹闸保留，不予续跑
            with Path(cmd[cmd.index("--out") + 1]).open("w") as stream:
                print("\t".join(HEADER), file=stream)
                for i in range(int(cmd[cmd.index("--games") + 1])):
                    print("\t".join(str(c) for c in self.mirror(9734006 + i, 1 + i % 2, 1, 0)), file=stream)
            kwargs["stdout"].write("mcts: 12 searchable decisions, 0 fell back; "
                                   "void simulations 0 (clone 0); internal faults 0 in 1 kinds\n")
            kwargs["stdout"].write("blank plays 0 on 0 cards without behaviour\n")
        with patch.object(matrix.subprocess, "run", side_effect=simulate):
            parser = argparse.ArgumentParser()
            arena.configure(parser)
            args = ["--candidate", str(root / "a"), "--champion", str(root / "b"), "--dll", str(root / "sim"),
                    "--out", str(root / "run"), "--games", "2", "--seed", "9734006"]
            with self.assertRaises(ValueError):
                arena.run(parser.parse_args(args))
            self.assertTrue((root / "run" / "plan.json").exists())
            self.assertFalse((root / "run" / "result.json").exists())
            with self.assertRaisesRegex(ValueError, "changed during the previous arena"):
                arena.review(root / "run")
            (root / "a").write_text("a")
            with self.assertRaisesRegex(ValueError, "changed during the previous arena"):
                arena.run(parser.parse_args(args + ["--out", str(root / "resumed"), "--resume-from", str(root / "run")]))
            self.assertFalse((root / "resumed").exists())

    def test_resume_reuses_complete_evidence_and_reruns_damaged_matchups_in_pairs(self):
        args, simulate = self.resume_fixture()
        with patch.object(matrix.subprocess, "run", side_effect=simulate):
            expected = arena.run(args)
        (args.out / "102-candidate2.tsv").unlink()
        (args.out / "104-candidate1.log").write_bytes(b"\xff no summary")
        saved = {file.name: file.read_bytes() for file in args.out.iterdir()}
        out = self.tmp_path / "resumed"
        args.out, args.resume_from = out, args.out
        with patch.object(matrix.subprocess, "run", side_effect=simulate) as run:
            result = arena.run(args)
        commands = [call.args[0] for call in run.call_args_list]
        self.assertEqual([cmd[cmd.index("--seed") + 1] for cmd in commands], ["102", "102", "104", "104"])
        self.assertEqual([Path(cmd[cmd.index("--model") + 1]).name for cmd in commands], ["a", "b", "a", "b"])
        self.assertEqual(result, expected)
        self.assertEqual(arena.review(out), result)
        self.assertEqual({file.name: file.read_bytes() for file in args.resume_from.iterdir()}, saved)
        for name, data in saved.items():
            if name.startswith("100-"):
                self.assertEqual((out / name).read_bytes(), data)

    def test_resume_can_continue_an_interrupted_run_with_one_complete_matchup(self):
        args, simulate = self.resume_fixture()

        def interrupted(cmd, **kwargs):
            if cmd[cmd.index("--seed") + 1] == "102":
                raise subprocess.CalledProcessError(1, cmd)
            return simulate(cmd, **kwargs)

        with patch.object(matrix.subprocess, "run", side_effect=interrupted), self.assertRaises(subprocess.CalledProcessError):
            arena.run(args)
        self.assertFalse((args.out / "result.json").exists())
        args.resume_from, args.out = args.out, self.tmp_path / "resumed"
        with patch.object(matrix.subprocess, "run", side_effect=simulate) as run:
            self.assertEqual(arena.run(args)["pairs"], 6)
        self.assertEqual(run.call_count, 4)

    def test_resume_rejects_changed_schedule_budget_or_fingerprints_before_creating_out(self):
        args, simulate = self.resume_fixture()
        with patch.object(matrix.subprocess, "run", side_effect=simulate):
            arena.run(args)
        replacement = self.tmp_path / "replacement"
        replacement.mkdir()
        for path in (args.candidate, args.champion, args.dll):
            (replacement / path.name).write_text("different bytes")
        args.resume_from, args.out = args.out, self.tmp_path / "resumed"
        cases = (("schedule", dict(decks=list(reversed(args.decks)))), ("schedule", dict(seed=101)), ("schedule", dict(games=4)),
                 ("sims", dict(sims=32)), ("wave", dict(wave=4)),
                 *(("sha256", {key: replacement / getattr(args, key).name}) for key in ("candidate", "champion", "dll")))
        for key, changed in cases:
            with self.subTest(changed=changed), self.assertRaisesRegex(ValueError, f"resume plan differs in {key}"):
                arena.run(argparse.Namespace(**(vars(args) | changed)))
            self.assertFalse(args.out.exists())

    def test_resume_reruns_linked_evidence_and_rejects_a_linked_plan(self):
        args, simulate = self.resume_fixture()
        with patch.object(matrix.subprocess, "run", side_effect=simulate):
            arena.run(args)
        linked_log = args.out / "100-candidate1.log"
        real_log = linked_log.rename(self.tmp_path / "external.log")
        try:
            linked_log.symlink_to(real_log)
        except (OSError, NotImplementedError) as error:
            self.skipTest(f"symlinks unavailable: {error}")
        args.resume_from, args.out = args.out, self.tmp_path / "resumed"
        with patch.object(matrix.subprocess, "run", side_effect=simulate) as run:
            arena.run(args)
        self.assertEqual([call.args[0][call.args[0].index("--seed") + 1] for call in run.call_args_list], ["100", "100"])
        self.assertTrue(linked_log.is_symlink())
        linked_plan = args.resume_from / "plan.json"
        real_plan = linked_plan.rename(self.tmp_path / "external.json")
        linked_plan.symlink_to(real_plan)
        args.out = self.tmp_path / "uncreated"
        with self.assertRaisesRegex(ValueError, "arena evidence is not a regular file"):
            arena.run(args)
        self.assertFalse(args.out.exists())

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
        result = rules.assess(rules.Schedule(("a",), 2, 1), lambda *_: ([1, 2], [], stats))
        self.assertEqual(result["health"]["max_steps"], 5)
        self.assertEqual(result["health"]["completed"], 12)
        self.assertEqual(result["depth"]["turn2"], .5)
        self.assertEqual(result["refused_share"], 1 / 3)
        stats["refused_leaves"] = 6
        refused = rules.assess(rules.Schedule(("a",), 2, 1), lambda *_: ([1, 2], [], stats))
        self.assertIn("all leaves refused", refused["blocked"])

    def test_attempt_denominator_shares(self):
        """汇总行带 attempts（格式 5 起的搜索出口分账）：拒答和死路加截断都按尝试数摊，只降级不拦判定。"""
        p = self.tmp_path / "quality.log"
        p.write_text("mcts: 4 searchable decisions, 0 fell back to the first legal action (0.0%), the tree picked in 4 (100.0%),"
                     " attempts 8, root visits 6 overall (1.5 of 16 per decision), 10 ms total (2.5 ms per decision);"
                     " segments clone 0 / world 0 / tree 0 / encode 0 / eval 0 ms (disjoint); tree reuse candidates 0 (0.0%);"
                     " worlds 0 sampled, provenance redrawn 0, residual kept 0, keep short 0, install failures 0;"
                     " void simulations 0 (clone 0 / eval 0 / install 0 / act 0 / root 0);"
                     " refused leaves 2 (dead ends 1 / truncated 1 / illegal values 0); wave size 32; overflow decisions 0;"
                     " internal faults 0 in 0 kinds\n"
                     "search depth: 6 completed, 16 steps, max 5, turn+1 4, turn+2 3, turn+4 1\n"
                     "blank plays 0 on 0 cards without behaviour\n")
        stats = matrix.health(p, True)
        self.assertEqual((stats["attempts"], stats["refused_leaves"], stats["dead_ends"], stats["truncated"],
                          stats["illegal_values"]), (8, 2, 1, 1, 0))
        result = rules.assess(rules.Schedule(("a",), 2, 1), lambda *_: ([1, 2], [], stats))
        self.assertEqual(result["refused_share"], 4 / 16)
        self.assertEqual(result["dead_share"], 4 / 16)
        self.assertEqual(result["health_status"], "degraded")
        self.assertNotIn("degraded", result["blocked"])
        clean = dict(stats, refused_leaves=0, dead_ends=0, truncated=0)
        self.assertEqual(rules.assess(rules.Schedule(("a",), 2, 1), lambda *_: ([1, 2], [], clean))["health_status"], "ok")
