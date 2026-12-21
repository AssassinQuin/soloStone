"""覆盖量具的汇总脚本: 缺卡清单按卡牌 ID 汇总, 近似原型(没有成型牌表)单独列出。"""
import json
import os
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
        # 实现集权威 dump（引擎 Card.Implemented 全表, 二值）: analyze.py 拿它复核 cards.tsv 的状态。
        # 只放 fixture 里真实属于引擎表的行(AAA_001 已实现、CCC_003 未实现); absent 的两张不在引擎表里。
        (self.tmp_path / "implemented-dump.tsv").write_text(
            "id\timplemented\tset\ttype\tcollectible\nAAA_001\t1\tA\tMINION\t1\nCCC_003\t0\tC\tMINION\t1\n",
            encoding="utf-8")

    def _run(self, script):
        self._write()
        env = dict(os.environ, SOLOSTONE_IMPLEMENTED_DUMP=str(self.tmp_path / "implemented-dump.tsv"))
        done = subprocess.run([sys.executable, "-I", "-B", "-Xutf8", str(COVERAGE / script), str(self.tmp_path)],
                              capture_output=True, text=True, encoding="utf-8", env=env)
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


# 发现池覆盖率（tracker 队列③）：discovercov.py 吃实现集权威 dump + 零售卡表，按职业/费用/扩展包切面
# 量「已实现占比」。小 fixture 测聚合口径，不依赖真 dump（测试里造临时 TSV）。
DUMP_HEADER = "id\timplemented\tset\ttype\tcollectible"

# 零售卡表 fixture：覆盖三个切面、四种可玩类型、NeverGenerated 三类、QUEST、缺 dump 行的 absent 卡。
COV_CARDS = [
    {"id": "AAA_001", "dbfId": 1, "name": "Minion A", "type": "MINION", "cardClass": "WARRIOR",
     "cost": 3, "set": "SET_X", "collectible": True},
    {"id": "BBB_002", "dbfId": 2, "name": "Spell B", "type": "SPELL", "cardClass": "MAGE",
     "cost": 12, "set": "SET_X", "collectible": True},
    {"id": "CCC_003", "dbfId": 3, "name": "Weapon C", "type": "WEAPON", "cardClass": "ROGUE",
     "cost": 2, "set": "SET_Y", "collectible": True},
    {"id": "DDD_004", "dbfId": 4, "name": "Location D", "type": "LOCATION", "cardClass": "PRIEST",
     "cost": 1, "set": "SET_Y", "collectible": True, "mechanics": []},
    {"id": "EEE_005", "dbfId": 5, "name": "Quest E", "type": "SPELL", "cardClass": "HUNTER",
     "cost": 1, "set": "SET_X", "collectible": True, "mechanics": ["QUEST"]},
    {"id": "FFF_006", "dbfId": 6, "name": "Titan F", "type": "MINION", "cardClass": "WARRIOR",
     "cost": 8, "set": "SET_X", "collectible": True, "mechanics": ["TITAN"]},
    {"id": "GGG_007", "dbfId": 7, "name": "Ship G", "type": "SPELL", "cardClass": "NEUTRAL",
     "cost": 5, "set": "SET_X", "collectible": True, "mechanics": ["STARSHIP"]},
    {"id": "TOY_330", "dbfId": 8, "name": "Zilliax Deluxe 3000", "type": "MINION", "cardClass": "NEUTRAL",
     "cost": 9, "set": "SET_X", "collectible": True},
    {"id": "HHH_008", "dbfId": 9, "name": "Hero H", "type": "HERO", "cardClass": "WARRIOR",
     "cost": 0, "set": "SET_X", "collectible": True},
    {"id": "III_009", "dbfId": 10, "name": "Absent I", "type": "MINION", "cardClass": "MAGE",
     "cost": 4, "set": "SET_Z", "collectible": True},
    {"id": "JJJ_010", "dbfId": 1, "name": "Dup J", "type": "MINION", "cardClass": "MAGE",
     "cost": 4, "set": "SET_Z", "collectible": True},  # 与 AAA_001 同 dbf：去重掉（同一张卡算一张，#225）
    {"id": "KKK_011", "dbfId": 12, "name": "Battlegrounds K", "type": "MINION", "cardClass": "NEUTRAL",
     "cost": 2, "set": "BATTLEGROUNDS", "collectible": False},
]
# dump fixture：AAA 已实现（引擎 set 用数字 id，经 sets.json 映射）、BBB/CCC 未实现、DDD/III 表里没有。
COV_DUMP = [
    "AAA_001\t1\t1143\tMINION\t1",
    "BBB_002\t0\tSET_X\tSPELL\t1",
    "CCC_003\t0\tSET_Y\tWEAPON\t1",
]
COV_SETS = {"years": [{"name": "y", "sets": [{"id": 1143, "code": "SET_MAPPED"}]}], "core": {}}


class DiscoverCoverageTests(LeagueCase):
    def _run(self, *extra, dump_rows=COV_DUMP, header=DUMP_HEADER):
        (self.tmp_path / "dump.tsv").write_text("\n".join([header, *dump_rows]) + "\n", encoding="utf-8")
        (self.tmp_path / "cards.json").write_text(json.dumps(COV_CARDS), encoding="utf-8")
        (self.tmp_path / "sets.json").write_text(json.dumps(COV_SETS), encoding="utf-8")
        return subprocess.run(
            [sys.executable, "-I", "-B", "-Xutf8", str(COVERAGE / "discovercov.py"),
             "--dump", str(self.tmp_path / "dump.tsv"),
             "--cards", str(self.tmp_path / "cards.json"),
             "--sets", str(self.tmp_path / "sets.json"), *extra],
            capture_output=True, text=True, encoding="utf-8",
            env=dict(os.environ, SOLOSTONE_IMPLEMENTED_DUMP=str(self.tmp_path / "dump.tsv")))

    def test_discovercov_facets_and_universe(self):
        done = self._run("--out", str(self.tmp_path / "facets.tsv"),
                         "--detail", str(self.tmp_path / "detail.tsv"))
        self.assertEqual(done.returncode, 0, done.stderr)
        # universe = collectible 11 − QUEST/TITAN/STARSHIP/Zilliax3000/HERO − dbf 撞车 1 = 5；
        # 其中 absent 2（DDD_004、III_009，引擎表里没有）、unimpl 2（BBB、CCC）、impl 1（AAA）。
        self.assertIn("universe=5 implemented=1 (20.0%)", done.stdout)
        self.assertIn("unimpl_in_registry=2", done.stdout)
        self.assertIn("absent_from_registry=2", done.stdout)
        rows = {}
        with open(self.tmp_path / "facets.tsv", encoding="utf-8") as fh:
            next(fh)
            for line in fh:
                dim, value, pool, impl, share = line.rstrip("\n").split("\t")
                rows[(dim, value)] = (int(pool), int(impl), float(share))
        # class 切面：WARRIOR 只剩 AAA（F 是 Titan、H 是英雄，都不进池）；MAGE 是 BBB+III。
        self.assertEqual(rows[("class", "WARRIOR")], (1, 1, 100.0))
        self.assertEqual(rows[("class", "MAGE")], (2, 0, 0.0))
        # cost 切面：10 起并档（BBB cost 12）；set 切面：引擎数字 id 1143 经 sets.json 映射成 SET_MAPPED。
        self.assertEqual(rows[("cost", "10+")], (1, 0, 0.0))
        self.assertEqual(rows[("set", "SET_MAPPED")], (1, 1, 100.0))
        # 明细的 absent 行就是进池修复批的料单。
        detail = (self.tmp_path / "detail.tsv").read_text(encoding="utf-8")
        self.assertIn("III_009\tAbsent I\tMAGE\t4\tSET_Z\tabsent", detail)
        self.assertIn("DDD_004\tLocation D\tPRIEST\t1\tSET_Y\tabsent", detail)
        self.assertNotIn("EEE_005", detail)   # QUEST 不进 universe
        self.assertNotIn("TOY_330", detail)   # Zilliax 3000 不进 universe
        self.assertNotIn("HHH_008", detail)   # HERO 不进 universe

    def test_discovercov_missing_dump_fails_loudly(self):
        (self.tmp_path / "cards.json").write_text(json.dumps(COV_CARDS), encoding="utf-8")
        (self.tmp_path / "sets.json").write_text(json.dumps(COV_SETS), encoding="utf-8")
        done = subprocess.run(
            [sys.executable, "-I", "-B", "-Xutf8", str(COVERAGE / "discovercov.py"),
             "--dump", str(self.tmp_path / "missing.tsv"),
             "--cards", str(self.tmp_path / "cards.json"),
             "--sets", str(self.tmp_path / "sets.json")],
            capture_output=True, text=True, encoding="utf-8")
        self.assertNotEqual(done.returncode, 0)
        self.assertIn("implemented-dump.tsv 不存在", done.stderr)
        self.assertIn("--implemented-dump-only", done.stderr)   # 重建命令可见

    def test_discovercov_bad_header_and_nonbinary_fails(self):
        done = self._run(header="id\timpl")
        self.assertNotEqual(done.returncode, 0)
        self.assertIn("表头", done.stderr)
        done = self._run(dump_rows=["AAA_001\ttrue\tSET_X\tMINION\t1"])
        self.assertNotEqual(done.returncode, 0)
        self.assertIn("二值", done.stderr)
