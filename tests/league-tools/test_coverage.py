"""覆盖量具的汇总脚本: 缺卡清单按卡牌 ID 汇总, 近似原型(没有成型牌表)单独列出。"""
import subprocess
import sys
from pathlib import Path

from league_case import LeagueCase

COVERAGE = Path(__file__).resolve().parents[2] / "tools" / "league" / "coverage"

# cards.tsv 的列与 cardcov 输出一致。AAA_001 与 BBB_002 故意同名: 按名字做键会把两张卡并成一张。
CARDS_HEADER = ("status\tid\tdbf\tzh\tname\tset\ttype\tcopies\tversions\tgames\tprimary\tarch_n\t"
                "power\texcluded\tnote\tdecklist")
CARDS = [
    "impl\tAAA_001\t1\t同名卡\tSame\tA\tMINION\t2\t2\t9000\t1\t2\t1\t0\t\t1",
    "absent\tBBB_002\t2\t同名卡\tSame\tB\tSPELL\t1\t2\t9000\t1\t2\t0\t0\t\t1",
    "absent\tDDD_004\t4\t副牌卡\tSide\tD\tMINION\t1\t1\t5000\t0\t1\t0\t0\t\t0",
    "unimpl\tCCC_003\t3\t旧卡\tOld\tC\tMINION\t1\t2\t9000\t0\t2\t0\t0\t\t1",
]
# decks.tsv 没有表头: status arch games share version miss_n miss_ids(缺卡的 ID, 用 | 分隔)
DECKS = [
    "blocked\tBurn\t5000\t0.0500\tBurn v1\t1\tBBB_002",
    "blocked\tBurn\t3000\t0.0300\tBurn v2\t1\tCCC_003",
    "playable\tMirror\t4000\t0.0400\tMirror v1\t0\t",
    "approx\tBig\t2000\t0.0200\t(detail-page-tiles)\t2\tBBB_002|CCC_003",
]


class CoverageReportTests(LeagueCase):
    def _write(self):
        (self.tmp_path / "cards.tsv").write_text("\n".join([CARDS_HEADER, *CARDS]) + "\n", encoding="utf-8")
        (self.tmp_path / "decks.tsv").write_text("\n".join(DECKS) + "\n", encoding="utf-8")
        (self.tmp_path / "meta.tsv").write_text("total_games\t100000\n", encoding="utf-8")

    def _run(self, script):
        self._write()
        done = subprocess.run([sys.executable, "-I", "-B", str(COVERAGE / script), str(self.tmp_path)],
                              capture_output=True, text=True, encoding="utf-8")
        self.assertEqual(done.returncode, 0, done.stderr)
        return done.stdout

    def _report(self):
        self._run("analyze.py")
        return (self.tmp_path / "report.txt").read_text(encoding="utf-8")

    def test_analyze_counts_missing_by_card_id(self):
        report = self._report()

        # 牌表里的卡: 同名的 AAA_001 已实现、BBB_002 缺、CCC_003 没行为; 副牌组的 DDD_004 不算牌表内的卡。
        self.assertIn("cards=4 decklist=3 impl=1 unimpl=1 absent=1", report)
        # Burn 的主版本只缺 BBB_002; 同名的 AAA_001 已实现, 不能把它算成缺卡。
        self.assertIn("primary='Burn v1' missing= 1  BBB_002", report)
        self.assertIn("sum of primary missing = 1", report)
        self.assertIn("distinct = 1", report)

    def test_analyze_lists_approximate_archetypes_apart(self):
        report = self._report()

        # 近似原型没有成型牌表: 不进主版本统计, 自己一节, 缺卡照样按 ID 列出。
        self.assertIn("approx", report)
        self.assertIn("missing=2  BBB_002|CCC_003", report)
        self.assertIn("approximate distinct = 2", report)
        self.assertIn("decks=4 playable=1 blocked=2 approx=1", report)


class CoverageBatchTests(LeagueCase):
    def test_batches_reads_ids_and_total_and_skips_approximate(self):
        tmp = self.tmp_path
        (tmp / "cards.tsv").write_text("\n".join([CARDS_HEADER, *CARDS]) + "\n", encoding="utf-8")
        (tmp / "decks.tsv").write_text("\n".join(DECKS) + "\n", encoding="utf-8")
        (tmp / "meta.tsv").write_text("total_games\t100000\n", encoding="utf-8")
        done = subprocess.run([sys.executable, "-I", "-B", str(COVERAGE / "batches.py"), str(tmp)],
                              capture_output=True, text=True, encoding="utf-8")
        self.assertEqual(done.returncode, 0, done.stderr)
        out = done.stdout

        self.assertIn("approx (no deck lists, not planned): 1  Big", out)
        burn = [line for line in out.splitlines() if line.lstrip().startswith("Burn")]
        self.assertRegex(burn[0], r"versions=\s*1 .*new_cards=\s*1")
        self.assertRegex(burn[1], r"versions=\s*2 .*new_cards=\s*2")
        self.assertIn("arch_games=  5000", out)
        self.assertIn("C: all 3 listed versions", out)
