# -*- coding: utf-8 -*-
"""ab_report 的聚合语义测试：座位映射、口径分离、部分完成状态。"""
import importlib.util
import io
import os
import sys
import tempfile
import unittest

# 按文件路径加载，不把 tools/league 插进 sys.path——那里的 numbers.py 会遮蔽标准库 numbers，
# 后续任何模块再 import numpy 就炸（坑：tools/league 不能当包根）。
_SPEC = importlib.util.spec_from_file_location(
    "ab_report", os.path.join(os.path.dirname(__file__), "..", "..", "tools", "league", "ab_report.py"))
ab_report = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(ab_report)

HEAD = "key1\tkey2\tdeck1\tdeck2\tarchetype1\tarchetype2\tseed\tfirst\twinner\ttied\tfinished\tturns\tactions\thealth1\thealth2\terror\ttrace"


def _row(winner, tied="0", finished="1", a1="A", a2="B"):
    return "\t".join(["k", "k", "d1", "d2", a1, a2, "1", "1", winner, tied, finished,
                      "15", "60", "20", "0", "", ""])


class AbReportTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp()
        self.root = os.path.join(self.tmp, "selfplay")
        self.r6 = os.path.join(self.root, "round6")
        os.makedirs(self.r6)

    def _write(self, name, rows):
        with open(os.path.join(self.r6, name), "w", encoding="utf-8", newline="") as fh:
            fh.write(HEAD + "\n")
            for r in rows:
                fh.write(r + "\n")

    def test_seat_semantics_new1_winner1_is_new_win(self):
        # new1 里 winner=1 新胜、winner=2 旧胜；old1 里 winner=2 才是新胜（座位绑模型）
        self._write("ab-matrix-p0-new1.tsv", [_row("1"), _row("2"), _row("1", tied="1")])
        self._write("ab-matrix-p0-old1.tsv", [_row("2"), _row("1")])
        total, per = ab_report.matrix_partial(self.root, 6)
        new, old, tied, bad = total
        # new1: w1=新胜、w2=旧胜；old1: w2=新胜、w1=旧胜 → 新 2、旧 2、平 1
        self.assertEqual((new, old, tied, bad), (2, 2, 1, 0))
        self.assertEqual(per[0][0], "配对 0")

    def test_pair_names_from_pairs_file(self):
        with open(os.path.join(self.r6, "ab-matrix-pairs-r6.tsv"), "w", encoding="utf-8") as fh:
            fh.write("0|野猪术对奇迹贼|aa|bb|60\n1|A对B|cc|dd|60\n")
        names = ab_report.pair_names(self.root, 6)
        self.assertEqual(names["0"], "野猪术 对 奇迹贼")
        total, per = ab_report.matrix_partial(self.root, 6)
        # 只有清单、没有分片文件 → 空结果不报错（配对清单不制造空配对行）
        self.assertEqual((total, per), ((0, 0, 0, 0), []))

    def test_summary_report_parses_closed_round(self):
        with open(os.path.join(self.r6, "ab-matrix-r6-summary.txt"), "w", encoding="utf-8") as fh:
            fh.write("矩阵 A/B：新模型跨 12 个配对共 720 局，胜 408（56.7%）\n"
                     "  Boarlock对Boarlock：37/60 = 61.7%\n")
        (games, wins, pct), per = ab_report.summary_report(self.r6, 6)
        self.assertEqual((games, wins, pct), ("720", "408", "56.7"))
        self.assertEqual(per[0], ("Boarlock对Boarlock", "37", "60", "61.7"))

    def test_partial_and_summary_are_mutually_exclusive(self):
        # 收口后 summary 在而分片聚合口径不应再当主读数
        self._write("ab-matrix-p0-new1.tsv", [_row("1")])
        with open(os.path.join(self.r6, "ab-matrix-r6-summary.txt"), "w", encoding="utf-8") as fh:
            fh.write("矩阵 A/B：新模型跨 1 个配对共 30 局，胜 20（66.7%）\n")
        s = ab_report.summary_report(self.r6, 6)
        self.assertIsNotNone(s[0])
        out = io.StringIO()
        stdout, sys.stdout = sys.stdout, out
        try:
            ab_report.main(["--round", "6", "--root", self.root])
        finally:
            sys.stdout = stdout
        self.assertIn("收口口径", out.getvalue())
        self.assertNotIn("跑一半", out.getvalue())

    def test_invalid_rows_counted_not_scored(self):
        self._write("ab-matrix-p1-new1.tsv", [_row("1", finished="0"), _row("9")])
        total, _ = ab_report.matrix_partial(self.root, 6)
        self.assertEqual((total[0], total[1], total[3]), (0, 0, 2))

    def test_canary_and_mirror_missing_are_silent(self):
        out = io.StringIO()
        stdout, sys.stdout = sys.stdout, out
        try:
            ab_report.main(["--round", "6", "--root", self.root])
        finally:
            sys.stdout = stdout
        self.assertNotIn("镜像", out.getvalue())
        self.assertNotIn("金丝雀", out.getvalue())


if __name__ == "__main__":
    unittest.main()
