"""hsmonk_compare(tools/league/train/hsmonk_compare.py)的测试：映射加载（null 与非法值）、HSMonk 页缺
win_rate 的容错、镜像任务的双座记账（一胜一负）与跨原型记账、缺文件计数、min-games 的「样本不足」排除、
Wilson 区间数值、share_all 加权聚合与最终判定行、渲染与 CLI 端到端。
样本 fixture 照 test_train.write_samples 的同一布局写小 .ls5（只填读侧要的字段）；samples 要 numpy，
没有就整组跳过（训练 venv 之外装不上 torch 不影响这组）。"""
import json
import struct
import sys
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
TOOLS = HERE.parents[1] / "tools"
for entry in (str(TOOLS), str(HERE)):
    if entry not in sys.path:
        sys.path.insert(0, entry)

_MISSING = "league.train 的样本读侧装不上（samples 要 numpy）"
try:
    from league.train import samples as S
    from league.train import hsmonk_compare as H
except ImportError as _exc:                                    # numpy 缺的宿主：整组跳过
    S = H = None
    _MISSING = f"league.train 的样本读侧装不上（{_exc}）"

ARCH_NAMES = ["Alpha", "Beta", "Gamma", "Delta"]
SEED = 1000
META = {"archetypes": [{"name": "Alpha", "share_all": 0.6}, {"name": "Beta", "share_all": 0.3},
                       {"name": "Gamma", "share_all": None}, {"name": "Delta", "share_all": 0.1},
                       {"name": "Epsilon", "share_all": 0.05}]}
MAP = {"Alpha": "alpha", "Beta": None, "Gamma": "gamma", "Delta": "delta", "Epsilon": None}
# 任务行（行号, tag, DECK, OPP, 局数）：镜像、跨原型、无对照、可对照、缺文件、本地行
ROWS = [(1, "Alpha_mirror", "@Alpha", "@Alpha", 3),
        (2, "Alpha_vs_Beta", "@Alpha", "@Beta", 2),
        (3, "Gamma_mirror", "@Gamma", "@Gamma", 1),
        (4, "Delta_mirror", "@Delta", "@Delta", 1),
        (5, "Epsilon_mirror", "@Epsilon", "@Epsilon", 1),
        (6, "Alpha_vs_local_x", "@Alpha", "abc123", 1)]


def _decision(seat):
    """一个最小决定：固定 19 行（固定 18 + 激活），无动作行；工具只读它的座位。"""
    n = S.FIXED_ROWS + S.ACTIVATION_ROWS
    return dict(seat=seat, turn=1, kind=1, label=0, phase=1, value=0.0, hand=0, mine=0, theirs=0,
                counts=0, actions=0, rows=[(0, -1)] * n, num=[[0] * S.WIDTH] * n, arows=[], anum=[])


def write_ls5(path, games, seat):
    """照 test_train.write_samples 的同一布局（格式 5）写一份单座位小文件。games 每项是
    (winner, finished, mine_arch, their_arch)；每局挂一个座位为 seat 的最小决定，质量块全 0。"""
    vocab = ["CARD_00"]
    out = bytearray(S.MAGIC)
    out += struct.pack("<ii", S.WIDTH, len(vocab))
    for name in vocab:
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
    arch = dict(names=ARCH_NAMES, classes=["Warlock"] * len(ARCH_NAMES),
                shares=[10000] * len(ARCH_NAMES), profiles=[[0] * S.PROFILE_LEN for _ in ARCH_NAMES])
    out += struct.pack("<i", len(arch["names"]))
    for name, card_class, share, profile in zip(arch["names"], arch["classes"], arch["shares"], arch["profiles"]):
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
        raw = card_class.encode("utf-8")
        out += bytes([len(raw)]) + raw
        out += struct.pack("<i", share)
        out += struct.pack(f"<{S.PROFILE_LEN}h", *profile)
    raw = "fixture".encode("utf-8")
    out += bytes([len(raw)]) + raw
    total_decisions = 0
    for number, (winner, finished, mine, theirs) in enumerate(games):
        decisions = [_decision(seat)]
        total_decisions += len(decisions)
        out += struct.pack("<iiiii", number, finished, winner, 10, len(decisions))
        out += struct.pack("<ii", mine, theirs)
        out += struct.pack(f"<{S.PROFILE_LEN}h", *[0] * S.PROFILE_LEN)
        out += struct.pack("<8i", *([0] * 8))
        out += struct.pack("<ii", SEED + number, 1)
        for deck_id in ("", ""):
            raw = deck_id.encode("utf-8")
            out += bytes([len(raw)]) + raw
        out += struct.pack("<i", 0)                        # 终局痕迹 0 对
        out += struct.pack("<i", len(decisions))
        for index, d in enumerate(decisions):
            out += struct.pack("<iiiiiifiiiiii", index, d["seat"], d["turn"], d["kind"], d["label"],
                               d["phase"], d["value"], d["hand"], d["mine"], d["theirs"], d["counts"],
                               d["actions"], 0)
            out += struct.pack("<I7i", 0, 0, 0, 0, 0, 0, 0, 0)   # 格式 5 的质量块
            out += struct.pack("<i", len(d["rows"]))
            for card, _ in d["rows"]:
                out += struct.pack("<i", card)
            for _, second in d["rows"]:
                out += struct.pack("<i", second)
            for deck in [-1] * len(d["rows"]):
                out += struct.pack("<i", deck)
            for numbers in d["num"]:
                out += struct.pack(f"<{S.WIDTH}h", *numbers)
            out += struct.pack("<i", len(d["arows"]))
    out += struct.pack("<8i", -1, sum(1 for g in games if g[1] == 0), 0, len(games), total_decisions, 0, 0, 0)
    out += struct.pack("<2q", 0, 0)
    path.write_bytes(out)


def put_hsmonk(directory, slug, meta):
    """写一份 hsmonk slug 页：meta 原样进 {"meta": ...}。"""
    (Path(directory) / f"{slug}.json").write_text(json.dumps({"slug": slug, "meta": meta}), encoding="utf-8")


def build_fixture(directory):
    """固定六行任务的样本与对照数据：返回 (rows, 行号 → 各座位文件的 (winner, finished) 清单)。
    每份文件标自己的记录原型（mine）：镜像行两边同原型，跨原型行各记各的。"""
    plans = {
        1: {1: ([(1, 1), (1, 1), (0, 1)], 0), 2: ([(2, 1), (2, 0), (1, 1)], 0)},   # Alpha 镜像：平局 + 未完局各一
        2: {1: ([(2, 1), (2, 1)], 0), 2: ([(2, 1), (2, 1)], 1)},                   # Alpha（seat1）输两局、Beta（seat2）赢两局
        3: {1: ([(1, 1)], 2), 2: ([(1, 1)], 2)},                                   # Gamma 镜像（两份文件是同一批局）
        4: {1: ([(1, 1)], 3), 2: ([(1, 1)], 3)},                                   # Delta 镜像（同上）
    }
    for line_no, seats in plans.items():
        for seat, (games, mine) in seats.items():
            games = [(w, f, mine, 0) for w, f in games]
            write_ls5(Path(directory) / f"games-{H.seed_of(SEED, line_no)}-seat{seat}.ls5", games, seat)
    return ROWS, plans


@unittest.skipIf(H is None, _MISSING)
class WilsonTests(unittest.TestCase):
    def test_reference_values(self):
        """区间数值钉在标准公式上（z=1.95996…）：p=0.5 的对称、端点截断、0 局开整个区间。"""
        for wins, n, low, high in ((3, 6, 0.187616, 0.812384), (1, 2, 0.094531, 0.905469),
                                   (50, 100, 0.403832, 0.596168), (4, 8, 0.215216, 0.784784)):
            got = H.wilson(wins, n)
            self.assertAlmostEqual(got[0], low, places=4, msg=f"wilson({wins},{n}) 下沿")
            self.assertAlmostEqual(got[1], high, places=4, msg=f"wilson({wins},{n}) 上沿")
        self.assertEqual(H.wilson(0, 0), (0.0, 1.0))
        self.assertEqual(H.wilson(5, 5)[1], 1.0)                   # 上沿截到 1；下沿 0.5655（Wilson 不钉满）
        self.assertAlmostEqual(H.wilson(5, 5)[0], 0.565518, places=4)


@unittest.skipIf(H is None, _MISSING)
class MapAndHsmonkTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(self.dir.cleanup)
        self.root = Path(self.dir.name)

    def test_load_map_keeps_nulls(self):
        path = self.root / "map.json"
        path.write_text(json.dumps({"Alpha": "alpha", "Beta": None}), encoding="utf-8")
        self.assertEqual(H.load_map(path), {"Alpha": "alpha", "Beta": None})

    def test_load_map_rejects_non_string_slug(self):
        path = self.root / "map.json"
        path.write_text(json.dumps({"Alpha": 5}), encoding="utf-8")
        with self.assertRaises(SystemExit):
            H.load_map(path)

    def test_hsmonk_win_rate_missing_field_and_file(self):
        put_hsmonk(self.root, "alpha", {"win_rate": 58, "name": "Alpha"})
        put_hsmonk(self.root, "gamma", {"name": "Gamma"})          # meta.win_rate 缺
        self.assertEqual(H.hsmonk_win_rate(self.root, "alpha"), 58.0)
        self.assertIsNone(H.hsmonk_win_rate(self.root, "gamma"))   # 缺字段 → 无对照，不炸
        self.assertIsNone(H.hsmonk_win_rate(self.root, "no-such-page"))


@unittest.skipIf(H is None, _MISSING)
class CollectTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(self.dir.cleanup)
        self.root = Path(self.dir.name)
        self.rows, _ = build_fixture(self.root)

    def test_mirror_double_seat_accounting(self):
        """镜像行两个座位都记 Alpha（一胜一负互补）；跨原型行各记各的；平局与未完局不进 n。"""
        data = H.collect(self.root, self.rows, SEED)
        tally = data["tally"]
        self.assertEqual(tally["Alpha"], {"games": 8, "n": 6, "wins": 3, "ties": 1, "unfinished": 1})
        self.assertEqual(tally["Beta"], {"games": 2, "n": 2, "wins": 2, "ties": 0, "unfinished": 0})
        self.assertEqual(tally["Gamma"], {"games": 2, "n": 2, "wins": 1, "ties": 0, "unfinished": 0})
        self.assertEqual(tally["Delta"], {"games": 2, "n": 2, "wins": 1, "ties": 0, "unfinished": 0})

    def test_file_counters_and_local_rows(self):
        data = H.collect(self.root, self.rows, SEED)
        self.assertEqual(data["files"], {"expected_rows": 5, "found": 8, "missing": 2, "read_errors": 0,
                                         "games": 14})
        self.assertEqual(data["local"], [{"deck": "@Alpha", "opp": "abc123", "rows": 1, "games": 1, "files": 0}])
        self.assertEqual(data["seat_mismatch"], [])

    def test_seat_mismatch_counts_and_accounts_by_sample_side(self):
        """样本侧原型与任务表对不上：计数进 seat_mismatch，记账跟样本侧（数据赢过假设）。"""
        write_ls5(self.root / f"games-{H.seed_of(SEED, 7)}-seat1.ls5", [(1, 1, 1, 0)], 1)  # mine=Beta
        rows = self.rows + [(7, "X_vs_Y", "@Alpha", "@Beta", 1)]
        data = H.collect(self.root, rows, SEED)
        self.assertEqual(len(data["seat_mismatch"]), 1)
        self.assertEqual(data["seat_mismatch"][0]["expected"], "Alpha")
        self.assertEqual(data["seat_mismatch"][0]["mismatched"], 1)
        self.assertEqual(data["tally"]["Beta"]["n"], 3)            # 原 2 局 + 错位文件里 Beta 的 1 胜

    def test_truncated_file_is_counted_not_fatal(self):
        path = self.root / f"games-{H.seed_of(SEED, 8)}-seat1.ls5"
        write_ls5(path, [(1, 1, 0, 0)], 1)
        path.write_bytes(path.read_bytes()[:-6])                   # 剁掉文件尾：读侧报错，计数跳过
        rows = self.rows + [(8, "Trunc_mirror", "@Alpha", "@Alpha", 1)]
        data = H.collect(self.root, rows, SEED)
        self.assertEqual(data["files"]["read_errors"], 1)


@unittest.skipIf(H is None, _MISSING)
class SummarizeTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(self.dir.cleanup)
        self.root = Path(self.dir.name)
        self.rows, _ = build_fixture(self.root)
        self.data = H.collect(self.root, self.rows, SEED)
        self.meta_path = self.root / "meta.json"
        self.meta_path.write_text(json.dumps(META), encoding="utf-8")
        self.map_path = self.root / "map.json"
        self.map_path.write_text(json.dumps(MAP), encoding="utf-8")
        put_hsmonk(self.root, "alpha", {"win_rate": 40})
        put_hsmonk(self.root, "gamma", {"name": "Gamma"})          # 无 win_rate：无对照
        put_hsmonk(self.root, "delta", {"win_rate": 0})

    def test_min_games_marks_and_excludes(self):
        out = H.summarize(self.data, self.meta_path, H.load_map(self.map_path), self.root, min_games=3)
        by_name = {e["name"]: e for e in out["entries"]}
        self.assertTrue(by_name["Alpha"]["sufficient"])
        for name in ("Beta", "Gamma", "Delta"):
            self.assertFalse(by_name[name]["sufficient"], name)
            self.assertIsNone(by_name[name]["verdict"], name)
        # 可用的只有 Alpha：share 0.6 全在它身上，聚合就是它自己的读数
        agg = out["aggregate"]
        self.assertEqual(agg["usable"], 1)
        self.assertAlmostEqual(agg["weight_sum"], 0.6)
        self.assertAlmostEqual(agg["rate_weighted"], 0.5)
        self.assertAlmostEqual(agg["hsmonk_weighted"], 40.0)
        self.assertEqual(agg["verdict"], "FAIL")                   # 区间下沿 18.8% < 40%
        self.assertEqual(out["verdict"]["per_archetype"], {"passed": 0, "compared": 1})

    def test_verdict_pass_fail_and_share_weighted_aggregate(self):
        out = H.summarize(self.data, self.meta_path, H.load_map(self.map_path), self.root, min_games=2)
        by_name = {e["name"]: e for e in out["entries"]}
        self.assertEqual(by_name["Alpha"]["verdict"], "FAIL")      # 下沿 18.8% < 40
        self.assertEqual(by_name["Delta"]["verdict"], "PASS")      # 下沿 9.5% ≥ 0
        self.assertIsNone(by_name["Beta"]["verdict"])              # slug null：无对照不判定
        self.assertIsNone(by_name["Gamma"]["verdict"])             # win_rate 缺：无对照不判定
        self.assertIsNone(by_name["Beta"]["hsmonk"])
        self.assertIsNone(by_name["Gamma"]["hsmonk"])
        agg = out["aggregate"]
        self.assertEqual(agg["usable"], 2)
        self.assertAlmostEqual(agg["rate_weighted"], (0.6 * 0.5 + 0.1 * 0.5) / 0.7)
        self.assertAlmostEqual(agg["hsmonk_weighted"], (0.6 * 40 + 0.1 * 0) / 0.7, places=4)
        self.assertEqual(agg["verdict"], "FAIL")                   # 池化下沿 21.5% < 34.3%
        self.assertEqual(out["verdict"]["per_archetype"], {"passed": 1, "compared": 2})
        self.assertEqual(agg["n_pool"], 8)
        self.assertAlmostEqual(agg["wilson_low"], 0.215216, places=4)

    def test_share_weights_move_the_aggregate_verdict(self):
        """同一批局、share 换成 Delta 主导：加权 HSMonk 压到 2.1%，聚合判定翻成 PASS——权重口径的闸。"""
        meta = dict(META, archetypes=[{"name": "Alpha", "share_all": 0.05}, {"name": "Beta", "share_all": 0.02},
                                      {"name": "Gamma", "share_all": None}, {"name": "Delta", "share_all": 0.9},
                                      {"name": "Epsilon", "share_all": 0.03}])
        path = self.root / "meta2.json"
        path.write_text(json.dumps(meta), encoding="utf-8")
        out = H.summarize(self.data, path, H.load_map(self.map_path), self.root, min_games=2)
        agg = out["aggregate"]
        self.assertAlmostEqual(agg["hsmonk_weighted"], (0.05 * 40 + 0.9 * 0) / 0.95, places=4)
        self.assertEqual(agg["verdict"], "PASS")


@unittest.skipIf(H is None, _MISSING)
class RenderAndMainTests(unittest.TestCase):
    def test_render_marks_insufficient_and_unmapped(self):
        dir_ = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(dir_.cleanup)
        root = Path(dir_.name)
        rows, _ = build_fixture(root)
        data = H.collect(root, rows, SEED)
        meta_path = root / "meta.json"
        meta_path.write_text(json.dumps(META), encoding="utf-8")
        map_path = root / "map.json"
        map_path.write_text(json.dumps(MAP), encoding="utf-8")
        put_hsmonk(root, "alpha", {"win_rate": 40})
        put_hsmonk(root, "gamma", {"name": "Gamma"})
        put_hsmonk(root, "delta", {"win_rate": 0})
        summary = H.summarize(data, meta_path, H.load_map(map_path), root, 3)
        text = H.render(2, "dir", "tasks.tsv", SEED, 3, data, summary)
        assert "样本不足" in text
        assert "无 HSMonk 对照" in text
        assert "HSMonk 判定：逐原型" in text
        assert "本地清单" in text and "abc123" in text

    def test_main_end_to_end_writes_md_and_json(self):
        dir_ = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(dir_.cleanup)
        root = Path(dir_.name)
        samples = root / "round2"
        samples.mkdir()
        # round 2 的种子基是 42000：镜像 4 局全胜（seat1 视角），跨原型 Beta 在 seat2 全胜，Epsilon 缺文件。
        write_ls5(samples / "games-42000-seat1.ls5", [(1, 1, 0, 0)] * 2, 1)
        write_ls5(samples / "games-42000-seat2.ls5", [(2, 1, 0, 0)] * 2, 2)
        write_ls5(samples / "games-43000-seat1.ls5", [(2, 1, 0, 0)] * 2, 1)
        write_ls5(samples / "games-43000-seat2.ls5", [(2, 1, 1, 0)] * 2, 2)
        (samples / "tasks-r2.tsv").write_text(
            "Alpha_mirror|@Alpha|@Alpha|2\nAlpha_vs_Beta|@Alpha|@Beta|2\nEpsilon_mirror|@Epsilon|@Epsilon|1\n",
            encoding="utf-8")
        meta = root / "meta.json"
        meta.write_text(json.dumps({"archetypes": [{"name": "Alpha", "share_all": 0.6},
                                                   {"name": "Beta", "share_all": 0.3},
                                                   {"name": "Epsilon", "share_all": 0.1}]}), encoding="utf-8")
        map_path = root / "map.json"
        map_path.write_text(json.dumps({"Alpha": "alpha", "Beta": None, "Epsilon": None}), encoding="utf-8")
        put_hsmonk(root, "alpha", {"win_rate": 40})
        md = root / "report.md"
        rc = H.main(["--round", "2", "--out", str(md), "--samples", str(samples), "--meta", str(meta),
                     "--map", str(map_path), "--hsmonk", str(root), "--min-games", "2"])
        self.assertEqual(rc, 0)
        report = json.loads(md.with_suffix(".json").read_text(encoding="utf-8"))
        self.assertEqual(report["seed_base"], 42000)
        self.assertEqual(report["files"]["found"], 4)
        self.assertEqual(report["files"]["missing"], 2)
        self.assertEqual(len(report["entries"]), 2)
        self.assertEqual(report["verdict"]["per_archetype"], {"passed": 0, "compared": 1})
        text = md.read_text(encoding="utf-8")
        assert "round-2 HSMonk 对照" in text
        assert "无 HSMonk 对照" in text
        assert "缺 2" in text
        assert "聚合约简 FAIL" in text


if __name__ == "__main__":
    unittest.main()
