"""attribution(tools/league/attribution.py)的测试：手写的最小 .ls5 上 card / route 的条件计数与 delta 算术。
覆盖：窗内/窗外与回合边界（≤ --turn）、换牌决定的动作不进条件、没打完的局两侧都不进、平局 0.5、
n_with + n_without = 打完局数、win_without 无分母时是「-」、--out 的 TSV/JSON 两形、route 的牌表键×类号分组、
--routes 载荷读回与现算同表。宿主 Python（无 torch）可跑：只 import league.train.samples（numpy）。
样本文件自己写（test_train 的 write_samples 走 torch 闸后的 S，这组不拉它），格式照 solostone-samples/5。"""
import io
import json
import contextlib
import os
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

import numpy as np  # noqa: E402

from league.train import samples as S  # noqa: E402
from league import attribution as A  # noqa: E402

CACHE = None
VOCAB = ["AAA", "BBB", "CCC"]
ARCH = dict(names=["Boarlock", "Mirror", "Pirate"], classes=["Warlock", "Warlock", "Warrior"],
            shares=[5000, 3000, 2000], profiles=[[i + j % 5 for j in range(S.PROFILE_LEN)] for i in range(3)])


def setUpModule():
    """样本缓存挪到临时目录并安静：CLI 冒烟走真 load（带缓存），不往仓库的 private/train-run/cache 里写东西。"""
    global CACHE
    CACHE = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
    os.environ["SOLOSTONE_SAMPLE_CACHE"] = CACHE.name
    S.VERBOSE = False


def tearDownModule():
    if CACHE is not None:
        if os.environ.get("SOLOSTONE_SAMPLE_CACHE") == CACHE.name:
            del os.environ["SOLOSTONE_SAMPLE_CACHE"]
        CACHE.cleanup()


def _string(out, text):
    raw = text.encode("utf-8")
    out += bytes([len(raw)]) + raw


def _state_block(out, hand=2):
    """最小状态块：18 固定行 + 1 激活 + hand 行手牌，四列全空（卡/第二卡/原型 -1，数 0）——归因不读状态行，只核行数。"""
    rows = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand
    out += struct.pack("<i", rows)
    for _ in range(3):
        out += struct.pack(f"<{rows}i", *([-1] * rows))
    out += struct.pack(f"<{rows * S.WIDTH}h", *([0] * (rows * S.WIDTH)))


def _decision(out, seat, turn, kind, plays):
    """一个决定：头（13 个数接 8 个 int 的质量块，84 字节）在前，然后手牌 2、随从与计数 0 的状态块，动作行 = plays
    （每项一个动作行的卡，第二卡 -1、数 0）；答案 0、往后模拟 0、质量块全 0——归因不读它们。"""
    out += struct.pack("<iiiiiifiiiiii", 0, seat, turn, kind, 0, 2, float("nan"), 2, 0, 0, 0, len(plays), 0)
    out += struct.pack("<I7i", 0, 0, 0, 0, 0, 0, 0, 0)
    _state_block(out)
    out += struct.pack("<i", len(plays))
    for card in plays:                                # 列主序：先全部动作行的卡，再全部第二卡（照读侧 _action_block）
        out += struct.pack("<i", card)
    for _ in plays:
        out += struct.pack("<i", -1)
    for _ in plays:
        out += struct.pack(f"<{S.WIDTH}h", *([0] * S.WIDTH))


def _game(out, number, winner, finished, turns, mine_arch, their_arch, decisions, trace=(), seed=0,
          mine_deck="deck-A"):
    """一份记录（一个座位记的一局）：头、画像、统计、种子与先手、两个牌表号、终局痕迹、决定。
    decisions 是 (seat, turn, kind, plays) 四元组。"""
    out += struct.pack("<iiiii", number, finished, winner, turns, len(decisions))
    out += struct.pack("<ii", mine_arch, their_arch)
    out += struct.pack(f"<{S.PROFILE_LEN}h", *([0] * S.PROFILE_LEN))
    out += struct.pack("<8i", *([0] * 8))
    out += struct.pack("<ii", seed, 1)
    _string(out, mine_deck)
    _string(out, "deck-B")
    out += struct.pack("<i", len(trace))
    for card, copies in trace:
        out += struct.pack("<ii", card, copies)
    out += struct.pack("<i", len(decisions))
    for seat, turn, kind, plays in decisions:
        _decision(out, seat, turn, kind, plays)


def write_ls5(path, games):
    """照 solostone-samples/5 写一份小文件：头（卡表、原型表、说明）、逐局、文件尾。"""
    out = bytearray(S.MAGIC)
    out += struct.pack("<ii", S.WIDTH, len(VOCAB))
    for name in VOCAB:
        _string(out, name)
    out += struct.pack("<i", len(ARCH["names"]))
    for name, card_class, share, profile in zip(ARCH["names"], ARCH["classes"], ARCH["shares"], ARCH["profiles"]):
        _string(out, name)
        _string(out, card_class)
        out += struct.pack("<i", share)
        out += struct.pack(f"<{S.PROFILE_LEN}h", *profile)
    _string(out, "test")
    for number, game in enumerate(games):
        _game(out, number, **game)
    out += struct.pack("<8i", -1, 0, 0, len(games), sum(len(g["decisions"]) for g in games), 0, 0, 0)
    out += struct.pack("<2q", 0, 0)
    path.write_bytes(bytes(out))


def fixture():
    """七局（都是一号位记的，对手牌表号随意）：
    g0 前窗（回合 3）打 AAA、赢；g1 前窗（回合 2）打 BBB、输；g2 前窗（回合 5）打 CCC、赢，第 7 回合又打 AAA（窗外）；
    g3 无前窗打出——普通决定第 8 回合打 AAA（窗外），另有一个带动作的换牌决定（kind 0：动作不许进条件）；
    g4 对 Pirate 前窗（回合 1）打 BBB、输；g5 没打完（前窗打了 AAA，也不许进）；g6 打平（winner 0，无打出、无牌表号）。"""
    return [
        dict(winner=1, finished=1, turns=12, mine_arch=0, their_arch=1, seed=101, trace=[(0, 1)],
             decisions=[(1, 0, 0, []), (1, 3, 1, [0]), (1, 9, 1, [0])]),
        dict(winner=2, finished=1, turns=14, mine_arch=0, their_arch=1, seed=102, trace=[(1, 1)],
             decisions=[(1, 0, 0, []), (1, 2, 1, [1])]),
        dict(winner=1, finished=1, turns=20, mine_arch=0, their_arch=1, seed=103, trace=[(2, 1)],
             decisions=[(1, 5, 1, [2]), (1, 7, 1, [0])]),
        dict(winner=1, finished=1, turns=12, mine_arch=0, their_arch=1, seed=104, trace=[(0, 1)],
             decisions=[(1, 0, 0, [0]), (1, 8, 1, [0])]),
        dict(winner=2, finished=1, turns=11, mine_arch=0, their_arch=2, seed=105, trace=[(1, 1)],
             decisions=[(1, 1, 1, [1])]),
        dict(winner=1, finished=0, turns=9, mine_arch=0, their_arch=1, seed=106, trace=[],
             decisions=[(1, 3, 1, [0])]),
        dict(winner=0, finished=1, turns=15, mine_arch=0, their_arch=2, seed=107, trace=[], mine_deck="",
             decisions=[(1, 4, 1, [])]),
    ]


def run_main(argv):
    """main 的 stdout 收进字符串，回 (退出码, 输出)。"""
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        rc = A.main(list(argv))
    return rc, buffer.getvalue()


def rows_of(output):
    """stdout 的 TSV 表（去掉表头）按行拆成字典。"""
    lines = output.splitlines()
    header = lines[0].split("\t")
    return [dict(zip(header, line.split("\t"))) for line in lines[1:]]


class PureDelta(unittest.TestCase):
    """纯函数核的算术：不落盘，直接喂逐局四元组。"""

    def test_plan_example_delta(self):
        """计划 §1 的例子：win_with 0.8、win_without 0.4 → delta 0.4；n_with + n_without = 总局数。"""
        games = [("X", "Y", frozenset({"AAA"}), 1.0)] * 4 + [("X", "Y", frozenset({"AAA"}), 0.0)] + \
                [("X", "Y", frozenset(), 1.0)] * 2 + [("X", "Y", frozenset(), 0.0)] * 3
        rows = A.card_delta(games)
        self.assertEqual(len(rows), 1)
        row = rows[0]
        self.assertEqual((row["own_arch"], row["opp_arch"], row["card_id"]), ("X", "Y", "AAA"))
        self.assertEqual((row["n_with"], row["n_without"]), (5, 5))
        self.assertAlmostEqual(row["win_with"], 0.8)
        self.assertAlmostEqual(row["win_without"], 0.4)
        self.assertAlmostEqual(row["delta"], 0.4)
        self.assertEqual(row["n_with"] + row["n_without"], 10)

    def test_draw_is_half_and_no_denominator_is_none(self):
        """平局按 0.5 进两侧的和；条件侧没有分母时 win_without、delta 是 None（TSV 的「-」）。"""
        games = [("X", "Y", frozenset({"AAA"}), 0.0), ("X", "Y", frozenset(), 0.5)]
        row = A.card_delta(games)[0]
        self.assertEqual(row["n_without"], 1)
        self.assertAlmostEqual(row["win_without"], 0.5)
        self.assertAlmostEqual(row["delta"], -0.5)
        bare = A.card_delta([("X", "Y", frozenset({"BBB"}), 1.0)])[0]
        self.assertIsNone(bare["win_without"])
        self.assertIsNone(bare["delta"])


class CardCommand(unittest.TestCase):
    """card 子命令：真文件上走窗、边界与剔除规则。"""

    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp())
        write_ls5(cls.tmp / "games-0.ls5", fixture())

    def test_turn6_table(self):
        """回合 6 的表：AAA 只算 g0（换牌动作与第 7/8 回合的打出都不进）、g5 没打完不进（n_without = 3 不是 4）、
        平局 0.5 进 Pirate 侧；n_with + n_without = 各自对阵的打完局数。"""
        rc, out = run_main(["card", "--samples", str(self.tmp), "--turn", "6"])
        self.assertEqual(rc, 0)
        self.assertEqual(out.splitlines()[0], "\t".join(A.COLUMNS))
        rows = {(r["own_arch"], r["opp_arch"], r["card_id"]): r for r in rows_of(out)}
        self.assertEqual(sorted(rows), [("Boarlock", "Mirror", "AAA"), ("Boarlock", "Mirror", "BBB"),
                                        ("Boarlock", "Mirror", "CCC"), ("Boarlock", "Pirate", "BBB")])
        aaa = rows[("Boarlock", "Mirror", "AAA")]
        self.assertEqual((aaa["n_with"], aaa["n_without"]), ("1", "3"))
        self.assertEqual((aaa["win_with"], aaa["win_without"], aaa["delta"]), ("1.0000", "0.6667", "0.3333"))
        bbb = rows[("Boarlock", "Mirror", "BBB")]
        self.assertEqual((bbb["win_with"], bbb["win_without"], bbb["delta"]), ("0.0000", "1.0000", "-1.0000"))
        pirate = rows[("Boarlock", "Pirate", "BBB")]
        self.assertEqual((pirate["win_with"], pirate["win_without"], pirate["delta"]), ("0.0000", "0.5000", "-0.5000"))
        for own, opp, card in rows:
            total = int(rows[(own, opp, card)]["n_with"]) + int(rows[(own, opp, card)]["n_without"])
            self.assertEqual(total, 4 if opp == "Mirror" else 2)

    def test_turn_window_moves(self):
        """窗到 10：g2 的第 7 回合与 g3 的第 8 回合 AAA 都进窗（3 胜 1 负，delta 1.0）；窗收到 4：CCC（回合 5）出窗。"""
        rc, out = run_main(["card", "--samples", str(self.tmp), "--turn", "10"])
        rows = {(r["own_arch"], r["opp_arch"], r["card_id"]): r for r in rows_of(out)}
        aaa = rows[("Boarlock", "Mirror", "AAA")]
        self.assertEqual((aaa["n_with"], aaa["n_without"], aaa["delta"]), ("3", "1", "1.0000"))
        rc, out = run_main(["card", "--samples", str(self.tmp), "--turn", "4"])
        rows = {(r["own_arch"], r["opp_arch"], r["card_id"]): r for r in rows_of(out)}
        self.assertNotIn(("Boarlock", "Mirror", "CCC"), rows)          # 回合 5 > 4：出窗（min-with 1 把零命中行压掉）
        self.assertIn(("Boarlock", "Mirror", "AAA"), rows)             # 回合 3 ≤ 4：还在

    def test_json_out(self):
        """--out 的 .json（父目录不存在就建——private/analysis/<stamp>/ 的落法）：meta 记录局数（7 份记录、
        6 局打完），行与 TSV 同值（无定义是 null）。"""
        out = self.tmp / "analysis" / "card.json"
        rc, _ = run_main(["card", "--samples", str(self.tmp), "--turn", "6", "--out", str(out)])
        self.assertEqual(rc, 0)
        payload = json.loads(out.read_text(encoding="utf-8"))
        self.assertEqual(payload["command"], "card")
        self.assertEqual((payload["games"], payload["games_finished"]), (7, 6))
        self.assertEqual(payload["turn"], 6)
        aaa = [r for r in payload["rows"] if r["card_id"] == "AAA"][0]
        self.assertEqual((aaa["n_with"], aaa["n_without"]), (1, 3))
        self.assertAlmostEqual(aaa["delta"], 1 / 3, places=4)

    def test_tsv_out_matches_stdout(self):
        """--out 的 TSV 与 stdout 的表逐字节一致。"""
        tsv = self.tmp / "card.tsv"
        rc, stdout = run_main(["card", "--samples", str(self.tmp), "--turn", "6"])
        rc2, summary = run_main(["card", "--samples", str(self.tmp), "--turn", "6", "--out", str(tsv)])
        self.assertEqual((rc, rc2), (0, 0))
        self.assertEqual(tsv.read_text(encoding="utf-8"), stdout)
        self.assertIn("[attribution] card: 4 行（2 组）、6/7 局打完进表", summary)


class RouteCommand(unittest.TestCase):
    """route 子命令：牌表键 × 类号分组、--routes 载荷读回。"""

    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp())
        write_ls5(cls.tmp / "games-0.ls5", fixture())
        s = S.load([cls.tmp / "games-0.ls5"], cache=False)
        # 现算与训练同配方（赢了的打完局；g6 平局与没牌表号的进不了拟合）：先拟一份，存成 to_json 载荷供 --routes 读。
        cls.routes = S.Routes.fit(s, np.nonzero(s.won())[0], classes=2, min_games=2, min_share=0.05)
        (cls.tmp / "routes.json").write_text(json.dumps(cls.routes.to_json(s.vocab), ensure_ascii=False), encoding="utf-8")

    def test_route_groups(self):
        """组名 = 牌表键 # 类号；AAA 只在它赢的类里有行、CCC 的类没有分母（win_without 是「-」）；
        没牌表号的 g6 进不了任何路线组（routes_unrouted 计数）。"""
        out = self.tmp / "route.json"
        rc, _ = run_main(["route", "--samples", str(self.tmp), "--turn", "6", "--classes", "2",
                          "--min-games", "2", "--out", str(out)])
        self.assertEqual(rc, 0)
        payload = json.loads(out.read_text(encoding="utf-8"))
        self.assertEqual(payload["command"], "route")
        self.assertEqual(payload["routes_unrouted"], 1)                # g6：打完但键是 arch:Boarlock、没聚到类
        rows = {(r["route"], r["card_id"]): r for r in payload["rows"]}
        self.assertEqual(sorted(rows), [("deck-A#0", "AAA"), ("deck-A#0", "BBB"), ("deck-A#1", "CCC")])
        aaa = rows[("deck-A#0", "AAA")]                                # 类 0 = g0、g1、g3、g4：AAA 只在 g0 打出
        self.assertEqual((aaa["n_with"], aaa["n_without"]), (1, 3))
        self.assertAlmostEqual(aaa["delta"], 2 / 3, places=4)
        self.assertEqual(rows[("deck-A#1", "CCC")]["n_without"], 0)    # 类 1 只有 g2 一局：没有「没打出」的对照
        for (route, card), row in rows.items():
            self.assertEqual(row["n_with"] + row["n_without"], 4 if route == "deck-A#0" else 1)

    def test_routes_payload_matches_fit(self):
        """--routes 读回训练存的 to_json 载荷：与现算的表逐字节一致（TSV 对 TSV）。"""
        rc1, first = run_main(["route", "--samples", str(self.tmp), "--turn", "6", "--classes", "2", "--min-games", "2"])
        tsv = self.tmp / "route.tsv"
        rc2, _ = run_main(["route", "--samples", str(self.tmp), "--turn", "6", "--routes", str(self.tmp / "routes.json"),
                           "--out", str(tsv)])
        self.assertEqual((rc1, rc2), (0, 0))
        self.assertEqual(tsv.read_text(encoding="utf-8"), first)

    def test_bad_routes_payload_is_a_cli_error(self):
        """--routes 给的不是 Routes 载荷：argparse 报错退出（SystemExit 2），不半途崩。"""
        (self.tmp / "junk.json").write_text("{}", encoding="utf-8")
        with self.assertRaises(SystemExit) as caught:
            run_main(["route", "--samples", str(self.tmp), "--routes", str(self.tmp / "junk.json")])
        self.assertEqual(caught.exception.code, 2)


if __name__ == "__main__":
    unittest.main()
