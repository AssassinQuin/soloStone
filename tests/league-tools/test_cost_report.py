"""cost_report(tools/league/cost_report.py): 数出来的数字来自库, 不猜; 副本用完就删, 原库一个字节不动。"""
import json
import sqlite3
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import cost_report  # noqa: E402

from league_case import LeagueCase  # noqa: E402

NOW = 1_800_000_000_000  # 固定的"现在", 毫秒; 行都相对它摆
DAY = 24 * 3600 * 1000

ROWS = [  # (会话, 距今, 总量, 输入, 缓存读, 输出)
    ("sess_alpha", 1 * 3600 * 1000, 1_000_000, 990_000, 980_000, 10_000),
    ("sess_alpha", 1 * DAY, 2_000_000, 1_980_000, 1_900_000, 20_000),
    ("sess_dwf-dwfrun-abc-hole_dead_actor_2_1", 2 * DAY, 500_000, 495_000, 490_000, 5_000),
    ("sess_dwf-dwfrun-abc-hole_dead_actor_2_2", 2 * DAY, 300_000, 297_000, 290_000, 3_000),
    ("sess_alpha", 10 * DAY, 9_000_000, 8_900_000, 8_800_000, 90_000),  # 窗口外
]


def make_db(path):
    conn = sqlite3.connect(path)
    conn.executescript(
        "create table model_usage (session_id text, started_at integer,"
        " computed_total_tokens integer, input_tokens integer,"
        " cache_read_input_tokens integer, output_tokens integer);"
        "create table tool_usage (session_id text, started_at integer, tool_name text);"
        "create table session (id text primary key, title text);")
    conn.executemany("insert into session values (?,?)",
                     [("sess_alpha", "修卡"), ("sess_beta", "")])
    conn.executemany("insert into model_usage values (?,?,?,?,?,?)",
                     [(sid, NOW - age, tot, i, cr, o) for sid, age, tot, i, cr, o in ROWS])
    conn.executemany("insert into tool_usage values (?,?,?)", [
        ("sess_alpha", NOW - 1 * 3600 * 1000, "Bash"),
        ("sess_alpha", NOW - 1 * 3600 * 1000, "Bash"),
        ("sess_dwf-dwfrun-abc-hole_dead_actor_2_1", NOW - 2 * DAY, "Read"),
    ])
    conn.commit()
    conn.close()


class Summarize(LeagueCase):
    def setUp(self):
        super().setUp()
        self.db = self.tmp_path / "db.sqlite"
        make_db(self.db)
        self.monkeypatch.setattr(cost_report.time, "time", lambda: NOW / 1000)

    def sum_(self, days, top=12):
        conn, tmp = cost_report.open_copy(self.db)
        try:
            return cost_report.summarize(conn, days, top)
        finally:
            conn.close()
            import shutil
            shutil.rmtree(tmp, ignore_errors=True)

    def test_totals_come_from_the_window(self):
        out = self.sum_(days=7)
        self.assertEqual(out["split"], (3_762_000, 3_660_000, 38_000, 3_800_000, 4))

    def test_the_window_excludes_old_rows(self):
        out = self.sum_(days=7)
        self.assertEqual(sum(t for _, t, _ in out["per_day"]), 3_800_000)
        out30 = self.sum_(days=30)
        self.assertEqual(out30["split"][3], 12_800_000)

    def test_sessions_rank_and_rollup_lanes_by_run(self):
        out = self.sum_(days=7)
        self.assertEqual(out["sessions"][0][:3], ("sess_alpha", "修卡", 3_000_000))
        self.assertEqual(out["runs"], [("sess_dwf-dwfrun-abc", 800_000, 2, 2)])

    def test_tool_counts(self):
        out = self.sum_(days=7)
        self.assertIn(("Bash", 2), out["tools"])
        self.assertIn(("Read", 1), out["tools"])

    def test_text_and_json(self):
        text, out = cost_report.report_from(self.db, days=7)
        self.assertIn("3,800,000", text)
        self.assertIn("abc  800,000  2  2", text)
        self.assertIn("lane hole_dead_actor_2_1", text)
        self.assertEqual(json.loads(json.dumps(out))["split"][3], 3_800_000)


class Copy(LeagueCase):
    def test_copy_is_removed_and_source_untouched(self):
        db = self.tmp_path / "db.sqlite"
        make_db(db)
        before = db.read_bytes()
        made = []

        def fake_mkdtemp(prefix=None):
            path = self.tmp_path / "report-copy"
            path.mkdir()
            made.append(path)
            return str(path)

        self.monkeypatch.setattr(cost_report.tempfile, "mkdtemp", fake_mkdtemp)
        cost_report.report_from(db, days=7)
        self.assertEqual(len(made), 1)
        self.assertFalse(made[0].exists())
        self.assertEqual(db.read_bytes(), before)

    def test_missing_db_says_where(self):
        with self.assertRaises(SystemExit):
            cost_report.report_from(self.tmp_path / "none.sqlite", days=7)


if __name__ == "__main__":
    unittest.main()
