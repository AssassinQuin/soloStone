"""logsetup.py 的测试: 统一日志的根/域/命名/标准头/保留期, 全项目日志只这一个定义处 (负责人 2026-12-20)。"""

import io
import os
import sys
import tempfile
import time
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import logsetup  # noqa: E402


class TestLogsetup(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / "logs"
        patcher = mock.patch.object(logsetup, "log_root", return_value=self.root)
        patcher.start()
        self.addCleanup(patcher.stop)

    def test_domains_are_fixed(self):
        self.assertEqual(logsetup.DOMAINS, ("container", "replay", "train", "gauge"))

    def test_job_path_names_and_header(self):
        path = logsetup.job_path("train", "selftest", "fit --heads value")
        self.assertEqual(path.parent, self.root / "train")
        self.assertTrue(path.name.endswith("-selftest.log"))
        header = path.read_text(encoding="utf-8").splitlines()[0]
        self.assertTrue(header.startswith("# "))
        self.assertIn("| train/selftest | fit --heads value", header)
        # 再写一次是追加，不是重建：标准头只有一行。
        logsetup.job_path("train", "selftest")
        self.assertEqual(path.read_text(encoding="utf-8").count("\n# "), 0)

    def test_unknown_domain_is_rejected(self):
        with self.assertRaises(ValueError):
            logsetup.job_path("elsewhere", "x")

    def test_prune_only_removes_old_logs_inside_the_root(self):
        old = logsetup.job_path("replay", "old")
        new = logsetup.job_path("replay", "new")
        outside = self.root.parent / "elsewhere.log"
        outside.write_text("x", encoding="utf-8")
        self.addCleanup(outside.unlink)
        stale = time.time() - 30 * 86400
        os.utime(old, (stale, stale))
        removed = logsetup.prune(days=14)
        self.assertIn(old, removed)
        self.assertFalse(old.exists())
        self.assertTrue(new.exists())
        self.assertTrue(outside.exists())

    def test_cli_prune_reports(self):
        logsetup.job_path("gauge", "x")
        out = io.StringIO()
        with redirect_stdout(out):
            code = logsetup._main(["--prune", "--days", "36500"])
        self.assertEqual(code, 0)
        self.assertIn("pruned 0", out.getvalue())

    def test_cli_path_prints_the_created_path(self):
        out = io.StringIO()
        with redirect_stdout(out):
            code = logsetup._main(["--path", "gauge", "printed"])
        self.assertEqual(code, 0)
        printed = Path(out.getvalue().strip())
        self.assertEqual(printed.parent, self.root / "gauge")
        self.assertTrue(printed.exists())


if __name__ == "__main__":
    unittest.main()
