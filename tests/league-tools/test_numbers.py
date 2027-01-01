"""numbers(tools/league/numbers.py): 从各段输出里取数字; 取不到就报错, 不猜。"""
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import numbers  # noqa: E402

from league_case import LeagueCase  # noqa: E402

GAUGE = ("ARCH\tBig Shaman\t307\t0.0010\t0\t0\t\n"
         "SUMMARY\tcards=689\timpl=661\tunimpl=28tabsent=0\tidmismatch=0\tdbf_collisions=2\n"
         "DECKS\ttotal=209\tplayable=131\tapprox=4\n"
         "GAMES\tmeta_total=314892\tprimary_total=50413\tprimary_playable_archetypes=11/32\n")


class Definitions(LeagueCase):
    def test_count_lines_counts_source_files_only(self):
        """各处行数(瘦身量具): 只数 .cs 和 .py, 不数 obj/ 和 bin/ 里的生成文件; 末尾没有换行的最后一行也算。"""
        folder = self.tmp_path / "sim"
        (folder / "obj").mkdir(parents=True)
        (folder / "a.cs").write_text("x\ny\n", encoding="utf-8")
        (folder / "b.py").write_text("z", encoding="utf-8")
        (folder / "notes.txt").write_text("not code\n", encoding="utf-8")
        (folder / "obj" / "g.cs").write_text("generated\n", encoding="utf-8")
        assert numbers.count_lines(folder) == 3

    def test_counts_lines_like_grep_c(self):
        self.assertEqual(numbers.count_definitions('{"id": "A"}\n{"id": "B"}\n{"x": 1}\n'), 2)

    def test_one_line_with_the_pattern_twice_is_one(self):
        self.assertEqual(numbers.count_definitions('{"id": "A", "id": "B"}\n'), 1)

    def test_empty(self):
        self.assertEqual(numbers.count_definitions(""), 0)


class ProofsAndTests(LeagueCase):
    def test_pass_line(self):
        self.assertEqual(numbers.parse_proofs("  smoke: 15 plays\nPASS 96 league proofs\n"), 96)

    def test_a_selected_run_counts_what_ran(self):
        self.assertEqual(numbers.parse_proofs("PASS 1 league proofs (card-AV_205)\n"), 1)

    def test_fail_line_reports_the_reds(self):
        """红了给出总数和红名单（league-replay 欠账期数字.py 不再报 MISSING）。"""
        self.assertEqual(numbers.parse_proofs("FAIL 1 of 224 league proofs: league-replay\n"),
                         "224 条里有红：league-replay")
        parsed = numbers.parse_proofs("FAIL 2 of 30 league proofs: card-a: x; card-b: y\n")
        self.assertIn("card-a", parsed)
        self.assertIn("card-b", parsed)

    def test_a_failure_is_not_a_number(self):
        with self.assertRaises(ValueError) as caught:
            numbers.parse_proofs("FAIL counter: a minion countered before it enters play\n  at CounterProof.cs:42\n")
        self.assertIn("FAIL counter", str(caught.exception))

    def test_ran_and_ok(self):
        self.assertEqual(numbers.parse_unittest("...\nRan 67 tests in 2.130s\n\nOK\n"), 67)

    def test_one_test_is_still_a_run(self):
        self.assertEqual(numbers.parse_unittest("Ran 1 test in 0.001s\n\nOK\n"), 1)

    def test_a_failed_or_unfinished_run_is_not_a_number(self):
        for text in ("Ran 67 tests in 2.130s\n\nFAILED (failures=1)\n", "Ran 3 tests in 0.1s\n\nKeyboardInterrupt\n", ""):
            with self.subTest(text=text), self.assertRaises(ValueError):
                numbers.parse_unittest(text)


class Gauge(LeagueCase):
    def test_the_five_numbers(self):
        self.assertEqual(numbers.parse_gauge(GAUGE),
                         {"cards": 28, "decks": 131, "deck_total": 209, "arch": 11, "arch_total": 32})

    def test_unimpl_comes_from_the_summary_not_from_a_card_row(self):
        # the GAMES line carries other totals; only DECKS says how many deck lists there are
        self.assertEqual(numbers.parse_gauge(GAUGE)["deck_total"], 209)

    def test_a_missing_line_is_not_a_number(self):
        for cut in ("DECKS", "GAMES", "SUMMARY"):
            text = "".join(line + "\n" for line in GAUGE.splitlines() if not line.startswith(cut))
            with self.subTest(cut=cut), self.assertRaises(ValueError):
                numbers.parse_gauge(text)


class Commands(LeagueCase):
    def test_the_container_is_called_in_fast_mode(self):
        self.assertEqual(numbers.container()[1:], ["tools/league/container.sh", "--fast"])

    def test_a_container_step_leaves_its_whole_output_in_a_log(self):
        # 负责人 2026-12-18: docker 里跑的所有内容都要有日志; 不进容器的步不写。
        class Done:
            stdout, stderr, returncode = "PASS 234 league proofs\n", "", 0

        with tempfile.TemporaryDirectory() as tmp, \
                mock.patch.object(numbers, "RUN_LOGS", Path(tmp) / "numbers-test"), \
                mock.patch.object(numbers.subprocess, "run", return_value=Done()):
            numbers._run(numbers.container() + [numbers.PROOF_COMMAND], "league proofs")
            numbers._run([sys.executable, "-c", "pass"], "tool tests")
            folder = Path(tmp) / "numbers-test"
            self.assertEqual((folder / "league-proofs.log").read_text(encoding="utf-8"), "PASS 234 league proofs\n")
            self.assertEqual([p.name for p in folder.iterdir()], ["league-proofs.log"])

    @unittest.skipUnless(os.name == "nt", "only Windows has a second bash in PATH")
    def test_on_windows_it_is_git_s_bash_not_the_wsl_one(self):
        # the WSL bash in System32 has no docker: the first run answered "failed to connect to the docker API"
        bash = Path(numbers.git_bash())
        self.assertTrue(bash.is_file(), bash)
        # <Git>\bin\bash.exe or <Git>\usr\bin\bash.exe
        self.assertIn("git", [bash.parent.parent.name.lower(), bash.parent.parent.parent.name.lower()])
        self.assertNotIn("system32", str(bash).lower())

    def test_red_proof_summary_blocks_delivery(self):
        for code, summary in [(0, "FAIL 1 of 470 league proofs: example"), (1, "PASS 470 league proofs")]:
            results = [mock.Mock(returncode=0, stdout="Ran 1 test in 1s\nOK", stderr=""),
                       mock.Mock(returncode=0), mock.Mock(returncode=code, stdout=summary, stderr="")]
            # Windows 的 git_bash() 会先 _run 一次 git --exec-path 探路径，按命令分派而不是数调用次数。
            def effect(command, label=None, env_override=None, _results=results):
                if command[:1] == ["git"]:
                    return mock.Mock(returncode=0, stdout="/git/mingw64/libexec/git-core\n", stderr="")
                return _results.pop(0)
            with mock.patch.object(numbers, "_run", side_effect=effect), mock.patch.object(sys, "stdout"):
                self.assertEqual(numbers.main([]), 1)

    def test_definition_only_does_not_require_container_results(self):
        with mock.patch.object(numbers, "_run") as run, mock.patch.object(sys, "stdout"):
            self.assertEqual(numbers.main(["--no-container"]), 0)
            run.assert_not_called()

    def test_the_gauge_reads_the_pool(self):
        self.assertIn("tools/league/coverage/cardcov.csproj -- " + numbers.META, numbers.GAUGE_COMMAND)
        self.assertTrue(numbers.META.startswith("data/league/"))

    def test_definitions_reads_the_committed_facts_file(self):
        self.assertEqual(numbers.FACTS.relative_to(numbers.ROOT).as_posix(), "facts/league/wild.json")
