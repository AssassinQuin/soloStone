"""format_lint 的工具测试：红（日期戳）/净（无戳）/文件头缺失三形态都要按口径判。进程内调用 lint()，
树形 glob 用临时目录注入，不碰真树。"""
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "league"))
import format_lint  # noqa: E402


class FormatLintTest(unittest.TestCase):
    def tmpfile(self, name, text):
        d = Path(self.enterContext(tempfile.TemporaryDirectory()))
        f = d / name
        f.write_text(text, encoding="utf-8")
        return f

    def test_dated_comment_is_red(self):
        f = self.tmpfile("a.cs", "// 修于 2026-12-27\npublic class A { }\n")  # format-lint:ok（夹具必须含日期串）
        findings = format_lint.lint([f], diff_mode=False, explicit=True)
        self.assertTrue(any("R1" in x for x in findings), findings)

    def test_clean_file_passes(self):
        f = self.tmpfile("b.py", "# 无日期戳的普通注释\nx = 1\n")
        self.assertEqual(format_lint.lint([f], diff_mode=False, explicit=True), [])

    def test_missing_header_is_red(self):
        d = Path(self.enterContext(tempfile.TemporaryDirectory()))
        f = d / "Sets" / "League" / "ZZ_foo.cs"
        f.parent.mkdir(parents=True)
        f.write_text("public static class ZZ_foo { }\n", encoding="utf-8")
        old = format_lint.HEADER_GLOBS
        format_lint.HEADER_GLOBS = (str(d / "Sets" / "League" / "*.cs"),)
        try:
            findings = format_lint.lint([f], diff_mode=False, explicit=True)
        finally:
            format_lint.HEADER_GLOBS = old
        self.assertTrue(any("R2" in x for x in findings), findings)

    def test_scan_roots_gate_outside_files(self):
        # 仓库外的文件不显式点名（diff 模式）就不查——--all/--diff 的扫描面只在树内。
        f = self.tmpfile("c.cs", "// 2026-01-01\nx\n")  # format-lint:ok（夹具）
        self.assertEqual(format_lint.lint([f], diff_mode=False), [])


if __name__ == "__main__":
    unittest.main()
