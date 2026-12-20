"""wait_job.sh 的测试: 长跑守候的探针契约 (0=完成 / 1=未完 / ≥2=探针坏了立刻中止)。

PITFALLS 2026-12-20 的泄漏教训(容器死了探针永远失败、until 循环空转)在这里钉死为行为:
探针 ≥2 中止、探活失败中止、--max-wait 兜底。跑不动 bash(WSL 的 System32\bash.exe 算没有)就跳过。
"""

import os
import shutil
import subprocess
import tempfile
import time
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[2] / "tools" / "league" / "wait_job.sh"


def _find_bash():
    """Git Bash / Linux bash 都行;Windows 的 System32\\bash.exe 是 WSL,对 Windows 临时路径是错的,算没有。"""
    candidates = [shutil.which("bash"),
                  r"C:\Program Files\Git\bin\bash.exe",
                  r"C:\Program Files\Git\usr\bin\bash.exe"]
    for c in candidates:
        if c and os.path.exists(c) and "system32" not in c.lower():
            return c
    return None


BASH = _find_bash()


def run_wait(args):
    return subprocess.run([BASH, str(SCRIPT)] + args, capture_output=True,
                          text=True, encoding="utf-8", errors="replace", timeout=60)


class TestWaitJob(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not BASH:
            raise unittest.SkipTest("没有可用的 bash(Git Bash/Linux),WSL 的算没有")
        if not SCRIPT.exists():
            cls.failAt = "wait_job.sh 不见了"
        else:
            cls.failAt = None

    def setUp(self):
        # 脚本文件本身是交付物,不是环境:缺了要红,不能静默跳过。
        if self.failAt:
            self.fail(self.failAt)
        self.tmp = tempfile.mkdtemp()

    def test_done_immediately(self):
        r = run_wait(["--probe", "exit 0"])
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertIn("done", r.stdout)

    def test_pending_then_done(self):
        # 计数文件: 前两次探测回 1(还没完),第三次回 0。
        c = os.path.join(self.tmp, "count").replace("\\", "/")
        with open(c, "w") as f:
            f.write("0")
        probe = f'n=$(cat "{c}"); n=$((n+1)); echo $n > "{c}"; [ "$n" -ge 3 ]'
        r = run_wait(["--probe", probe, "--interval", "1"])
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertIn("done", r.stdout)

    def test_broken_probe_aborts_instead_of_spinning(self):
        # docker exec 进已停容器回 125;契约: ≥2 立刻中止(exit 3),不空转到 max-wait。
        t0 = time.monotonic()
        r = run_wait(["--probe", "exit 125", "--interval", "1", "--max-wait", "30"])
        self.assertEqual(r.returncode, 3, r.stderr)
        self.assertLess(time.monotonic() - t0, 10, "探针坏了还在空转")
        self.assertIn("probe broke", r.stderr)

    def test_dead_job_aborts(self):
        # 探测未完成而探活失败 = job 死了(exit 4),不等超时。
        r = run_wait(["--probe", "exit 1", "--alive", "exit 9", "--interval", "1",
                      "--max-wait", "30"])
        self.assertEqual(r.returncode, 4, r.stderr)
        self.assertIn("job died", r.stderr)

    def test_timeout(self):
        r = run_wait(["--probe", "exit 1", "--interval", "1", "--max-wait", "2"])
        self.assertEqual(r.returncode, 5, r.stderr)
        self.assertIn("timed out", r.stderr)

    def test_log_tail_on_done(self):
        log = os.path.join(self.tmp, "job.log").replace("\\", "/")
        with open(log, "w") as f:
            f.write("line1\nline2\nline3\n")
        r = run_wait(["--probe", "exit 0", "--log", log, "--tail", "2"])
        self.assertEqual(r.returncode, 0, r.stderr)
        self.assertIn("line3", r.stdout)
        self.assertIn("line2", r.stdout)
        self.assertNotIn("line1", r.stdout)

    def test_quiet_suppresses_chatter(self):
        log = os.path.join(self.tmp, "job.log").replace("\\", "/")
        with open(log, "w") as f:
            f.write("noise\n")
        r = run_wait(["--probe", "exit 0", "--log", log, "--quiet"])
        self.assertEqual(r.returncode, 0)
        self.assertEqual(r.stdout, "")

    def test_usage_errors(self):
        self.assertEqual(run_wait([]).returncode, 2)
        self.assertEqual(run_wait(["--probe", "exit 0", "--wat"]).returncode, 2)


if __name__ == "__main__":
    unittest.main()
