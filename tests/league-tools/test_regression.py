"""并发回归的覆盖、失败传播与计时。"""
import io
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools/league"))
import regression


class Regression(unittest.TestCase):
    def test_python_worker_requires_its_own_summary(self):
        from unittest.mock import patch
        for output, code in [([], 1), (["Ran 1 test in 1s", "OK"], 0),
                             (["Ran 0 tests in 0s", "OK"], 1), (["Ran 1 test in 1s"], 1)]:
            with patch.object(regression.subprocess, "Popen") as process, patch("builtins.print"):
                child = process.return_value.__enter__.return_value
                child.stdout = output
                child.returncode = 0
                self.assertEqual(regression.tool_process("python", "main"), code)

    def test_python_partitions_are_disjoint_and_complete(self):
        class Learning(unittest.TestCase):
            def test_model(self):
                pass
        Learning.__module__ = "test_train"
        for case in (Learning, Regression):
            whole = regression.ToolsLoader("all").loadTestsFromTestCase(case)
            parts = [regression.ToolsLoader(stage).loadTestsFromTestCase(case)
                     for stage in ("main", "learning")]
            self.assertCountEqual([t.id() for s in parts for t in s], [t.id() for t in whole])
            self.assertEqual(parts[1].countTestCases(), int(case is Learning))

    def test_partition_preserves_shared_names_and_balances_long_groups(self):
        names = ["audit-legal", "league-samples", "league-determinism", "audit-legal", "new"]
        groups = regression.partition(names, 2)
        self.assertEqual(len(groups), 2)
        self.assertCountEqual([name for group in groups for name in group], set(names))
        self.assertFalse(any({"league-samples", "league-determinism"} <= set(g) for g in groups))
        self.assertEqual(regression.partition(names, 1), [list(dict.fromkeys(names))])

    def test_worker_must_finish_every_method(self):
        names = ["audit-legal", "audit-legal"]
        good = "PASS 2 league proofs (audit-legal)"
        for code, summary in [(0, ""), (0, "PASS 1 league proofs (audit-legal)"), (1, good),
                              (0, "PASS 2 league proofs (other)"), (0, "FAIL x\n" + good)]:
            self.assertFalse(regression.valid_worker(names, code, summary.splitlines()))
        self.assertTrue(regression.valid_worker(names, 0, [good]))

    def test_tool_log_reports_skips_errors_and_duration(self):
        class Example(unittest.TestCase):
            def test_error(self):
                raise RuntimeError("expected")
            def test_skip(self):
                self.skipTest("expected")
            def test_ok(self):
                pass

        stream = io.StringIO()
        suite = unittest.defaultTestLoader.loadTestsFromTestCase(Example)
        result = regression.run_suite(suite, stream)
        self.assertFalse(result.wasSuccessful())
        for status, name in [("ERROR", "error"), ("SKIP", "skip"), ("PASS", "ok")]:
            self.assertRegex(stream.getvalue(), rf"tool {status} .*test_{name} [0-9.]+s")
        self.assertEqual(stream.getvalue().count("tool START "), 3)
