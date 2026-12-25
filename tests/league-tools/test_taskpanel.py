"""任务面板(tools/league/taskpanel.py): push/set/del 的状态周期、show 的窗口滚动
（done 滚出、活动格全显示）、check 的拦停线不误报。机器巡检段不在此测（依赖宿主环境）。"""
import contextlib
import io
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import taskpanel  # noqa: E402


class TaskPanelTest(unittest.TestCase):
    def setUp(self):
        self._old = taskpanel.PANEL
        taskpanel.PANEL = os.path.join(tempfile.mkdtemp(), "panel.json")

    def tearDown(self):
        taskpanel.PANEL = self._old

    def show(self):
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            taskpanel.render(taskpanel.load(), 5)
        return buf.getvalue()

    def test_push_set_done_rolls_out(self):
        data = taskpanel.load()
        for i in range(6):
            data["tasks"].append({"id": f"t{i}", "step": f"步{i}", "expect": "期望",
                                  "status": "pending", "note": ""})
        taskpanel.save(data)
        # pending 只显示 5 格
        out = self.show()
        self.assertIn("t4", out)
        self.assertNotIn("t5", out)
        # 一格 running：活动格全显示，pending 凑满窗口
        data["tasks"][0]["status"] = "running"
        taskpanel.save(data)
        self.assertIn("t0", self.show())
        # done 滚出
        data["tasks"][0]["status"] = "done"
        taskpanel.save(data)
        out = self.show()
        self.assertNotIn("t0", out)
        self.assertIn("1 已完成滚出", out)

    def test_find_unknown_id_exits(self):
        with self.assertRaises(SystemExit):
            taskpanel.find(taskpanel.load(), "nope")

    def test_set_updates_status_and_note(self):
        data = taskpanel.load()
        data["tasks"].append({"id": "a", "step": "步", "expect": "期望", "status": "pending", "note": ""})
        taskpanel.save(data)
        t = taskpanel.find(data, "a")
        t["status"] = "running"
        t["note"] = "job-1"
        taskpanel.save(data)
        t2 = taskpanel.find(taskpanel.load(), "a")
        self.assertEqual((t2["status"], t2["note"]), ("running", "job-1"))

    def test_queue_state_flags_underfilled_panel(self):
        # 3 格活格 → 欠账告警（check 会拦停）；满 5 格 → 无告警；全 done → 只提醒不欠账
        data = taskpanel.load()
        for i in range(3):
            data["tasks"].append({"id": f"t{i}", "step": "步", "expect": "期望", "status": "pending", "note": ""})
        warns = taskpanel.queue_state(data)
        self.assertEqual(len(warns), 1)
        self.assertIn("欠账", warns[0])
        data["tasks"] += [{"id": f"t{i}", "step": "步", "expect": "期望", "status": "pending", "note": ""} for i in range(3, 5)]
        self.assertEqual(taskpanel.queue_state(data), [])
        for t in data["tasks"]:
            t["status"] = "done"
        warns = taskpanel.queue_state(data)
        self.assertEqual(len(warns), 1)
        self.assertNotIn("欠账", warns[0])


if __name__ == "__main__":
    unittest.main()
