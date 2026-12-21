"""实现集权威 dump 的 Python 消费面: defshape.implemented_ids 只认引擎 dump（二值），
无文本近似回退（R12）；coverage/analyze.py 拿 dump 逐行复核 cards.tsv 的实现状态。"""
import os
import subprocess
import sys
import unittest
from pathlib import Path

from league_case import LeagueCase

TOOLS = Path(__file__).resolve().parents[2] / "tools"
sys.path.insert(0, str(TOOLS))

from league import defshape  # noqa: E402

DUMP_HEADER = "id\timplemented\tset\ttype\tcollectible\n"
DUMP_ROWS = ("AAA_001\t1\tA\tMINION\t1\nBBB_002\t0\tB\tSPELL\t1\nCCC_003\t1\tC\tMINION\t0\n")


def write_dump(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


class ImplementedIdsTests(LeagueCase):
    def test_reads_implemented_rows_only(self):
        dump = self.tmp_path / "implemented-dump.tsv"
        write_dump(dump, DUMP_HEADER + DUMP_ROWS)
        self.monkeypatch.setattr(defshape, "DUMP", dump)
        # 二值过滤: implemented==1 的行进集合，==0 的不进（BBB_002）。
        self.assertEqual(defshape.implemented_ids(), {"AAA_001", "CCC_003"})

    def test_missing_dump_fails_loud_with_rebuild_command(self):
        self.monkeypatch.setattr(defshape, "DUMP", self.tmp_path / "no-such.tsv")
        with self.assertRaises(SystemExit) as caught:
            defshape.implemented_ids()
        # 响亮报错要带重建命令（R12: 不静默回退 grep 近似）。
        self.assertIn("--implemented-dump-only", str(caught.exception))
        self.assertIn("SOLOSTONE_DUMP_IMPLEMENTED", str(caught.exception))

    def test_foreign_header_fails_loud(self):
        dump = self.tmp_path / "implemented-dump.tsv"
        write_dump(dump, "card\tflag\nAAA_001\t1\n")
        self.monkeypatch.setattr(defshape, "DUMP", dump)
        with self.assertRaises(SystemExit) as caught:
            defshape.implemented_ids()
        self.assertIn("id/implemented", str(caught.exception))


# analyze.py 的复核夹具: cards.tsv 有表头, decks.tsv 没有(列: status arch games share version miss_n miss_ids)。
CARDS_HEADER = ("status\tid\tdbf\tzh\tname\tset\ttype\tcopies\tversions\tgames\tprimary\tarch_n\t"
                "power\texcluded\tnote\tdecklist")
DECKS = ["playable\tMirror\t4000\t0.0400\tMirror v1\t0\t"]


def run_analyze(base, dump_path):
    env = dict(os.environ, SOLOSTONE_IMPLEMENTED_DUMP=str(dump_path))
    return subprocess.run([sys.executable, "-I", "-B", "-Xutf8", str(TOOLS / "league" / "coverage" / "analyze.py"), str(base)],
                          capture_output=True, text=True, encoding="utf-8", env=env)


class AnalyzeDumpGateTests(LeagueCase):
    def _base(self, cards):
        (self.tmp_path / "cards.tsv").write_text("\n".join([CARDS_HEADER, *cards]) + "\n", encoding="utf-8")
        (self.tmp_path / "decks.tsv").write_text("\n".join(DECKS) + "\n", encoding="utf-8")
        return self.tmp_path

    def test_missing_dump_fails_with_rebuild_command(self):
        done = run_analyze(self._base(["impl\tAAA_001\t1\ta\tA\tA\tMINION\t1\t1\t1\t1\t1\t1\t0\t\t1"]),
                           self.tmp_path / "no-such.tsv")
        self.assertNotEqual(done.returncode, 0)
        self.assertIn("--implemented-dump-only", done.stderr)

    def test_status_contradicting_dump_fails_loud(self):
        dump = self.tmp_path / "implemented-dump.tsv"
        write_dump(dump, DUMP_HEADER + "AAA_001\t0\tA\tMINION\t1\n")
        done = run_analyze(self._base(["impl\tAAA_001\t1\ta\tA\tA\tMINION\t1\t1\t1\t1\t1\t1\t0\t\t1"]), dump)
        self.assertNotEqual(done.returncode, 0)
        self.assertIn("AAA_001", done.stderr)

    def test_absent_card_in_dump_fails_loud(self):
        # absent = 引擎表里没有这张卡; dump 里出现了就说明 cards.tsv 过期。
        dump = self.tmp_path / "implemented-dump.tsv"
        write_dump(dump, DUMP_HEADER + DUMP_ROWS)
        done = run_analyze(self._base(["absent\tBBB_002\t2\tb\tB\tB\tSPELL\t1\t1\t1\t1\t1\t0\t0\t\t1"]), dump)
        self.assertNotEqual(done.returncode, 0)
        self.assertIn("BBB_002", done.stderr)

    def test_consistent_status_passes(self):
        dump = self.tmp_path / "implemented-dump.tsv"
        write_dump(dump, DUMP_HEADER + DUMP_ROWS)
        done = run_analyze(self._base([
            "impl\tAAA_001\t1\ta\tA\tA\tMINION\t1\t1\t1\t1\t1\t1\t0\t\t1",
            "unimpl\tBBB_002\t2\tb\tB\tB\tSPELL\t1\t1\t1\t1\t1\t0\t0\t\t1",
        ]), dump)
        self.assertEqual(done.returncode, 0, done.stderr)


if __name__ == "__main__":
    unittest.main()
