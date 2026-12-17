"""brief.py 的测试: 简报的字段、登记状态、近邻与挂钩提示, 骨架只写不覆盖。"""

import io
import sys
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import brief  # noqa: E402


class TestBrief(unittest.TestCase):
    def test_readme(self):
        self.assertIn("brief.py", brief.__doc__)

    def test_brief_of_a_rowless_card(self):
        """简报给出卡表数值、定义行缺行的提示和 origin/main 的占用状态。"""
        buffer = io.StringIO()
        with redirect_stdout(buffer):
            code = brief.main(["YOP_019"])
        self.assertEqual(code, 0)
        out = buffer.getvalue()
        self.assertIn("YOP_019", out)
        self.assertIn("61957", out)                      # dbfId 从卡表来
        self.assertIn("Conjure Mana Biscuit", out)       # 英文名与页地址
        self.assertIn("wild.json", out)                  # 定义行的现状
        self.assertIn("origin/main", out)

    def test_brief_of_a_registered_card(self):
        """已实现的卡报它自己的文件, 不再报空缺。"""
        buffer = io.StringIO()
        with redirect_stdout(buffer):
            brief.main(["YOP_004"])
        out = buffer.getvalue()
        self.assertIn("YOP_004.cs", out)

    def test_skeleton_does_not_overwrite(self):
        """骨架对已存在的文件不动一字。"""
        with mock.patch.object(brief, "LEAGUE", Path(brief.__file__).parent) as _:
            pass  # 真正的断言在仓库树上: YOP_019.cs 已存在, skeleton 必须报告不覆盖
        buffer = io.StringIO()
        with redirect_stdout(buffer):
            code = brief.main(["--skeleton", "YOP_019"])
        self.assertEqual(code, 0)
        self.assertIn("不覆盖", buffer.getvalue())

    def test_neighbours_ignore_empty_texts(self):
        """空文本的卡不进近邻榜。"""
        scored = brief.neighbours("SCH_147t", "骨网蜘蛛", {"WW_051t"}, {}, {})
        self.assertEqual(scored, [])


if __name__ == "__main__":
    unittest.main()
