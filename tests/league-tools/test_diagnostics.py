"""diagnostics(tools/league/train/diagnostics.py)的测试：合成样本上 L1/L3 的机械检查各走一遍——-2 写入占比警报与
标签桶计数、row_kinds 分块不变性与分段直方图（把 2026-12-22 的历史分块 bug 复活进来，确认查得出来）、星形份额、
保底覆盖、访问熵；再加 CLI 冒烟（two_games 落盘成两份、退出码 1、报告 JSON 的形状）。
构造全部读 test_train 的 synthetic / write_samples / two_games；torch 不在这个 Python 里整组跳过。"""
import dataclasses
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

HERE = Path(__file__).resolve().parent
TOOLS = HERE.parents[1] / "tools"
for entry in (str(TOOLS), str(HERE)):
    if entry not in sys.path:
        sys.path.insert(0, entry)

from league.train import vc_runtime  # noqa: E402,F401  必须在 torch 之前：见那个文件的说明

import numpy as np  # noqa: E402

try:
    import torch
except ImportError:
    torch = None

if torch is not None:
    from league.train import samples as S
    from league.train import diagnostics as D
import test_train as TT  # noqa: E402

MISSING = "torch and onnxruntime are not in this Python (the training venv has them)"
CACHE = None


def setUpModule():
    """样本缓存挪到临时目录：测试不往仓库的 private/train-run/cache 里写东西（与 test_train 同一规矩）。"""
    global CACHE
    CACHE = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
    os.environ["SOLOSTONE_SAMPLE_CACHE"] = CACHE.name
    if torch is not None:
        S.VERBOSE = False


def tearDownModule():
    if CACHE is not None:
        if os.environ.get("SOLOSTONE_SAMPLE_CACHE") == CACHE.name:
            del os.environ["SOLOSTONE_SAMPLE_CACHE"]
        CACHE.cleanup()


def visits_written(s):
    """全部普通决定改成 -2 + 均匀访问分布（synthetic 的普通决定恒 3 个动作，各 1 票）：写入路径健康的样子。"""
    lab = np.asarray(s.label).copy()
    visits = np.full(s.decisions, None, dtype=object)
    for i in np.nonzero(np.asarray(s.kind) != 0)[0]:
        lab[i] = -2
        visits[i] = np.ones(int(s.actions[i]), dtype=np.int32)
    return dataclasses.replace(s, label=lab, visits=visits)


class _Sink:
    """吞掉 main 的进度打印（诊断行的内容在各层自己的测试里断言过）。"""

    def write(self, *args):
        return 0

    def flush(self):
        return None


class _quiet:
    def __enter__(self):
        self._out = sys.stdout
        sys.stdout = _Sink()
        return self

    def __exit__(self, *exc):
        sys.stdout = self._out
        return False


@unittest.skipIf(torch is None, MISSING)
class Layer1Tests(unittest.TestCase):
    """L1 管线完整性：标签桶、-2 写入占比警报、row_kinds 分块不变性与分段直方图。"""

    def test_labels_buckets_and_visits_alarm(self):
        """synthetic 没有 -2：L1 报 critical 的 visits-write；桶计数与合成构造一致；分块不变、分段直方图全对。"""
        s = TT.synthetic(decisions=8000, games=400, seed=5)
        mull = np.asarray(s.kind) == 0
        lab = np.asarray(s.label)
        alarms = []
        stats = D.layer1_pipeline(s, s.row_kinds(), ["a.ls4", "b.ls4"], None, alarms)
        checks = {(a["layer"], a["check"]) for a in alarms}
        self.assertIn(("L1", "visits-write"), checks)
        self.assertTrue(all(a["severity"] == "critical" for a in alarms if a["check"] == "visits-write"))
        self.assertEqual(stats["labels"]["play_decisions"], int((~mull).sum()))
        self.assertEqual(stats["labels"]["play_visits"], 0)
        self.assertEqual(stats["labels"]["play_index"], int((~mull & (lab >= 0)).sum()))
        self.assertEqual(stats["labels"]["mulligan_decisions"], int(mull.sum()))
        self.assertEqual(stats["labels"]["mulligan_labelled"], int(mull.sum()))    # 合成的换牌全带位掩码
        self.assertEqual(stats["visits_share_of_play"], 0.0)
        self.assertTrue(stats["row_kinds_chunk_invariant"])
        self.assertTrue(all(seg["global_rows_match"] for seg in stats["kind_histograms_by_segment"]))
        self.assertFalse([a for a in alarms if a["check"].startswith("row-kinds")])

    def test_visits_written_no_alarm(self):
        """全部普通决定写了 -2：不报警，占比 100%。"""
        s = visits_written(TT.synthetic(decisions=8000, games=400, seed=5))
        alarms = []
        stats = D.layer1_pipeline(s, s.row_kinds(), ["a.ls4"], None, alarms)
        self.assertEqual(stats["visits_share_of_play"], 1.0)
        self.assertFalse([a for a in alarms if a["check"] == "visits-write"])

    def test_row_kinds_chunk_broken_detected(self):
        """复活 2026-12-22 的历史 bug（position 减了绝对 start）：分块不变性与分段直方图两条都响。"""

        def broken(self):
            out = np.empty(self.rows, dtype=np.int8)
            for lo in range(0, self.decisions, S.KIND_CHUNK):
                hi = min(lo + S.KIND_CHUNK, self.decisions)
                lengths = self.lengths()[lo:hi]
                position = np.arange(int(lengths.sum())) - np.repeat(self.start[lo:hi], lengths)  # 老 bug：没减块内起点
                blocks = tuple(np.repeat(block[lo:hi], lengths) for block in (self.hand, self.mine, self.theirs, self.counts))
                out[self.start[lo]:self.start[hi]] = S.row_kinds(position, *blocks)
            return out

        s = TT.synthetic(decisions=60000, games=3000, seed=7)       # 决定数要跨过两档分块边界
        alarms = []
        with mock.patch.object(S.Samples, "row_kinds", broken):
            kinds = s.row_kinds()
            stats = D.layer1_pipeline(s, kinds, ["a.ls4"], None, alarms)
        checks = {a["check"] for a in alarms if a["layer"] == "L1"}
        self.assertIn("row-kinds-chunk", checks)
        self.assertIn("row-kinds-segment", checks)
        self.assertFalse(stats["row_kinds_chunk_invariant"])
        self.assertFalse(all(seg["global_rows_match"] for seg in stats["kind_histograms_by_segment"]))


@unittest.skipIf(torch is None, MISSING)
class Layer3Tests(unittest.TestCase):
    """L3 分布健康：星形份额、保底覆盖、访问熵。"""

    def test_star_share_and_floor(self):
        """synthetic 三个原型各 1/3 的决定份额：星形警报响（> 25%，mine/their 各一条）；保底 50 覆盖缺口响、保底 2 不响。"""
        s = TT.synthetic(decisions=8000, games=400, seed=5)
        alarms = []
        stats = D.layer3_distribution(s, alarms, floor=50)
        star = [a for a in alarms if a["check"] == "star-share"]
        self.assertEqual(len(star), 2)                                  # mine、their 两边各一条
        self.assertTrue(all(a["severity"] == "critical" for a in star))
        self.assertIn("Arch A", star[0]["detail"])
        expected_a = round(float(np.bincount(s.game, minlength=s.games)[np.asarray(s.mine_arch) == 0].sum()) / s.decisions, 4)
        self.assertEqual(stats["decision_share_mine"]["Arch A"], expected_a)
        small = []                                       # 每原型只有 ~3 局的小样本：保底 50 才响
        D.layer3_distribution(TT.synthetic(40), small, floor=50)
        self.assertEqual(len([a for a in small if a["check"] == "archetype-floor"]), 1)
        self.assertEqual(len([a for a in alarms if a["check"] == "archetype-floor"]), 0)
        healthy = []
        D.layer3_distribution(s, healthy, floor=2)
        self.assertFalse([a for a in healthy if a["check"] == "archetype-floor"])
        self.assertTrue([a for a in healthy if a["check"] == "star-share"])   # 星形与保底无关，还在

    def test_visits_entropy(self):
        """均匀访问分布（3 个动作各 1 票）：归一化熵 1.0、top-1 份额 1/3；没写 -2 的样本计数 0、熵 None。"""
        s = visits_written(TT.synthetic(decisions=8000, games=400, seed=5))
        play = int((np.asarray(s.kind) != 0).sum())
        alarms = []
        stats = D.layer3_distribution(s, alarms, floor=2)
        self.assertEqual(stats["visits_entropy"]["decisions_with_visits"], play)
        self.assertAlmostEqual(stats["visits_entropy"]["mean_normalized_entropy"], 1.0, places=6)
        self.assertAlmostEqual(stats["visits_entropy"]["mean_top1_share"], 1 / 3, delta=1e-3)
        self.assertEqual(stats["visits_entropy"]["all_zero"], 0)
        bare = D.layer3_distribution(TT.synthetic(40), [], floor=2)
        self.assertIsNone(bare["visits_entropy"]["mean_normalized_entropy"])
        self.assertEqual(bare["visits_entropy"]["decisions_with_visits"], 0)


@unittest.skipIf(torch is None, MISSING)
class CliTests(unittest.TestCase):
    """CLI 冒烟：两份文件一个任务，critical 警报退出码 1，报告 JSON 的形状与关键层。"""

    def test_main_exit_code_and_report(self):
        games = TT.two_games()
        tmp = Path(tempfile.mkdtemp())
        TT.write_samples(tmp / "games-1000-seat1.ls4", TT.VOCAB, "t", [games[0]], arch=TT.ARCH)
        TT.write_samples(tmp / "games-1000-seat2.ls4", TT.VOCAB, "t", [games[1]], arch=TT.ARCH)
        (tmp / "tasks-r4.tsv").write_text("tag|@Arch A|@Arch C|1\n", encoding="utf-8")
        out = tmp / "report.json"
        with _quiet():
            rc = D.main(["--samples", str(tmp), "--round", "4", "--out", str(out)])
        self.assertEqual(rc, 1)
        report = json.loads(out.read_text(encoding="utf-8"))
        self.assertEqual(report["round"], 4)
        self.assertEqual(report["stats"]["L1"]["files"], 2)
        self.assertEqual(report["stats"]["L1"]["tasks"]["expected_files"], 2)
        self.assertEqual(report["stats"]["L1"]["tasks"]["expected_records"], 2)
        self.assertEqual(report["stats"]["L1"]["games_per_file"]["min"], 1)
        self.assertTrue(str(report["stats"]["L2"]["skipped"]).startswith("没有 --model"))
        checks = {(a["layer"], a["check"], a["severity"]) for a in report["alarms"]}
        self.assertIn(("L1", "visits-write", "critical"), checks)
        self.assertIn(("L3", "star-share", "critical"), checks)
        self.assertIn(("L1", "unfinished", "warn"), checks)             # two_games 的第二局没打完
        self.assertTrue(all(a["layer"] in ("L1", "L2", "L3", "L4") for a in report["alarms"]))

    def test_main_empty_directory(self):
        tmp = Path(tempfile.mkdtemp())
        out = tmp / "report.json"
        with _quiet():
            rc = D.main(["--samples", str(tmp), "--round", "5", "--out", str(out)])
        self.assertEqual(rc, 1)
        report = json.loads(out.read_text(encoding="utf-8"))
        self.assertIn(("L1", "samples", "critical"), {(a["layer"], a["check"], a["severity"]) for a in report["alarms"]})


if __name__ == "__main__":
    unittest.main()
