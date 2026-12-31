"""mana_waste 的测试：空费口径（END_TURN 决策时剩费>0 求和、双座分开、无 END_TURN 为 0）、阈值边界
（30 过、31 降权）、manifest 往返，fit 侧 waste_weights 的降权与兼容（清单没提的文件一个数字不动、
清单过时响亮报错）。夹具在测试内按 solostone-samples/5 的排法直接造字节——单局块对齐
test_samples_search_value.write_ls5，局块循环成多局文件。fit 侧的 helper 在 torch 的模块里，
照 test_train 的惯例没有 torch 就整组跳过。"""
import gc
import json
import os
import struct
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

import numpy as np  # noqa: E402
from league_case import LeagueCase  # noqa: E402
from league import mana_waste as MW  # noqa: E402   torch-free（只吃 league.train.samples 和 numpy）
from league.train import samples as S  # noqa: E402

try:
    import torch
except ImportError:
    torch = None
if torch is not None:
    from league.train import batches as B

VOCAB = [f"CARD_{i:02d}" for i in range(8)]
TAG = "mana-waste-test"
TEST_CACHE = None
END_TURN, PLAY_CARD = 2, 6           # 引擎动作种类（PlayerTask.cs 的枚举序）；样本动作行写的是它加一
MISSING = "torch is not in this Python (the training venv has it)"


def setUpModule():
    """样本缓存挪到临时目录：测试不往仓库的 private/train-run/cache 里写东西。"""
    global TEST_CACHE
    TEST_CACHE = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
    os.environ["SOLOSTONE_SAMPLE_CACHE"] = TEST_CACHE.name
    S.VERBOSE = False


def tearDownModule():
    if TEST_CACHE is not None:
        if os.environ.get("SOLOSTONE_SAMPLE_CACHE") == TEST_CACHE.name:
            del os.environ["SOLOSTONE_SAMPLE_CACHE"]
        gc.collect()                      # 映射文件的句柄跟着 Samples 一起放掉，Windows 才删得动
        TEST_CACHE.cleanup()


def decision(*, label, seat=1, turn=5, mana=0, action_kind=(END_TURN,), kind=1, visits=None,
             hand=1, mine=1, theirs=1, counts=1):
    """一个决定：状态行 18 固定 + 1 激活 + 手/我的随从/对方随从/计数；第 1 行（我的资源）第 6 格放 mana，
    其余全 0。action_kind 是各动作行的引擎种类（写侧加一）；label 是答案（下标、-1 没答案、-2 访问次数、
    换牌决定是位掩码且 kind=0）。"""
    rows = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
    actions = len(action_kind)
    nums = np.zeros((rows, S.WIDTH), dtype=np.int16)
    nums[1, 6] = mana                                   # 固定第 1 行我的资源（S.FIXED_KINDS[1]==14），第 6 格剩余法力
    return dict(seat=seat, turn=turn, kind=kind, label=label, phase=3, value=0.5, hand=hand, mine=mine,
                theirs=theirs, counts=counts, actions=actions, visits=visits,
                cards=np.zeros((rows, 2), dtype=np.int64), decks=np.full(rows, -1, dtype=np.int64), nums=nums,
                acards=np.zeros((actions, 2), dtype=np.int64),
                anums=np.array([[k + 1] + [0] * (S.WIDTH - 1) for k in action_kind], dtype=np.int16).reshape(actions, S.WIDTH))


def write_ls5_games(path, games, *, tag=TAG):
    """照 solostone-samples/5 写一份多局文件：头（词表、空原型表、说明）、一局接一局（局块同
    test_samples_search_value.write_ls5 的单局排法，质量块全 0）、文件尾。"""
    out = bytearray(S.MAGIC)
    out += struct.pack("<ii", S.WIDTH, len(VOCAB))
    for name in VOCAB:
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
    out += struct.pack("<i", 0)                                            # 原型词表空
    raw = tag.encode("utf-8")
    out += bytes([len(raw)]) + raw
    total = 0
    for number, decisions in enumerate(games):
        out += struct.pack("<iiiii", number, 1, 1, 12, len(decisions))     # 序号、打完、赢家、回合数、记下的决定数
        out += struct.pack("<ii", -1, -1)                                  # 原型对
        out += struct.pack(f"<{S.PROFILE_LEN}h", *range(S.PROFILE_LEN))    # 我的画像
        out += struct.pack("<8i", *range(8))                               # 每局统计
        out += struct.pack("<ii", number, 1)                               # 种子、先手
        out += bytes([0, 0])                                               # 两边的牌表号（空串）
        out += struct.pack("<i", 0)                                        # 终局痕迹 0 对
        out += struct.pack("<i", len(decisions))                           # 决定数
        for index, d in enumerate(decisions):
            out += struct.pack("<iiiiiifiiiiii", index, d["seat"], d["turn"], d["kind"], d["label"], d["phase"], d["value"],
                               d["hand"], d["mine"], d["theirs"], d["counts"], d["actions"], 0)
            out += struct.pack("<I7i", 0, 0, 0, 0, 0, 0, 0, 0)             # 格式 5 的质量块
            rows = len(d["cards"])
            out += struct.pack("<i", rows)                                 # 状态行块的行数
            out += struct.pack(f"<{rows}i", *d["cards"][:, 0].tolist())
            out += struct.pack(f"<{rows}i", *d["cards"][:, 1].tolist())
            out += struct.pack(f"<{rows}i", *d["decks"].tolist())
            out += struct.pack(f"<{rows * S.WIDTH}h", *d["nums"].reshape(-1).tolist())
            out += struct.pack("<i", d["actions"])                         # 动作块的行数
            out += struct.pack(f"<{d['actions']}i", *d["acards"][:, 0].tolist())
            out += struct.pack(f"<{d['actions']}i", *d["acards"][:, 1].tolist())
            out += struct.pack(f"<{d['actions'] * S.WIDTH}h", *d["anums"].reshape(-1).tolist())
            if d["label"] == -2:
                visits = d["visits"]
                out += struct.pack("<i", len(visits)) + struct.pack(f"<{len(visits)}i", *visits)
        total += len(decisions)
    out += struct.pack("<8i", -1, 0, 0, len(games), total, 0, 0, 0)        # 文件尾：没打完、抛了、局数、决定数、
    out += struct.pack("<2q", 0, 0)                                        # 往后模拟、其中崩了、没打完、两个毫秒
    path.write_bytes(out)


class ManaWaste(LeagueCase):
    """口径与 manifest（torch-free，永远跑）。"""

    def records(self, games, threshold=30):
        path = self.tmp_path / "a.ls5"
        write_ls5_games(path, games)
        return MW.file_records(path, threshold, 0.25)[0]

    def test_no_end_turn_means_zero_waste(self):
        records = self.records([
            [decision(label=0, seat=1, mana=4, action_kind=[PLAY_CARD]),
             decision(label=0, seat=2, mana=9, action_kind=[PLAY_CARD, PLAY_CARD])],
        ])
        self.assertEqual((records[0]["seat1_waste"], records[0]["seat2_waste"]), (0, 0))
        self.assertFalse(records[0]["flagged"])

    def test_leftover_mana_sums_per_seat_on_end_turn_only(self):
        records = self.records([
            [decision(label=0, seat=1, mana=3),                     # END_TURN 剩 3：计
             decision(label=0, seat=1, mana=0),                     # 剩 0 收手：不计
             decision(label=0, seat=2, mana=7),                     # 座位 2 自己的账
             decision(label=-1, seat=2, mana=5),                    # 没答案：不认动作
             decision(label=0, seat=1, mana=9, action_kind=[PLAY_CARD]),   # 不是 END_TURN
             decision(label=0b11, kind=0, mana=8, action_kind=[])],        # 换牌的位掩码答案不是动作下标
        ])
        self.assertEqual((records[0]["seat1_waste"], records[0]["seat2_waste"]), (3, 7))

    def test_threshold_boundary_passes_at_30_flags_at_31(self):
        records = self.records([
            [decision(label=0, seat=1, mana=30)],                              # 30：过（阈值是严格大于）
            [decision(label=0, seat=1, mana=15), decision(label=0, seat=1, mana=16)],   # 15+16=31：降权
        ])
        self.assertFalse(records[0]["flagged"])
        self.assertEqual(records[0]["factor"], 1.0)
        self.assertTrue(records[1]["flagged"])
        self.assertEqual(records[1]["factor"], 0.25)

    def test_search_answer_follows_the_visits_argmax(self):
        records = self.records([
            [decision(label=-2, visits=[2, 9, 1], seat=1, mana=13, action_kind=[PLAY_CARD, END_TURN, PLAY_CARD]),
             decision(label=-2, visits=[0, 0], seat=1, mana=20, action_kind=[END_TURN, PLAY_CARD])],   # 访问全 0 是写侧回退：跳过
        ])
        self.assertEqual(records[0]["seat1_waste"], 13)

    def test_manifest_round_trip_through_the_cli(self):
        alpha = self.tmp_path / "alpha.ls5"
        beta = self.tmp_path / "beta.ls5"
        write_ls5_games(alpha, [[decision(label=0, seat=1, mana=31)]])
        write_ls5_games(beta, [[decision(label=0, seat=2, mana=2)],
                               [decision(label=0, seat=1, mana=30)]])
        out = self.tmp_path / "manifest.json"
        rc = MW.main([str(alpha), str(beta), "--out", str(out), "--threshold", "30"])
        self.assertEqual(rc, 0)
        data = json.loads(out.read_text(encoding="utf-8"))
        self.assertEqual(data["schema"], "solostone-mana-waste/1")
        self.assertEqual(data["threshold"], 30)
        self.assertEqual(data["totals"], {"files": 2, "games": 3, "flagged": 1})
        self.assertEqual(sorted(data["files"]), ["alpha.ls5", "beta.ls5"])
        flagged = data["files"]["alpha.ls5"]["records"][0]
        self.assertEqual(flagged, {"game": 0, "seat1_waste": 31, "seat2_waste": 0, "flagged": True, "factor": 0.25})
        passing = data["files"]["beta.ls5"]["records"][1]
        self.assertEqual((passing["seat1_waste"], passing["flagged"], passing["factor"]), (30, False, 1.0))
        self.assertEqual(data["files"]["beta.ls5"]["records"][0]["seat2_waste"], 2)


@unittest.skipIf(torch is None, MISSING)
class WasteWeights(LeagueCase):
    """fit 侧的 B.waste_weights：flagged 局整局乘因子、清单没提的文件不动、清单过时响亮报错。"""

    def sample_and_manifest(self, games, threshold=30):
        path = self.tmp_path / "w.ls5"
        write_ls5_games(path, games)
        s = S.load([path], cache=False)
        manifest = MW.build_manifest([path], threshold, 0.25)
        return s, manifest

    def test_flagged_game_lowers_only_its_decisions(self):
        s, manifest = self.sample_and_manifest([
            [decision(label=0, seat=1, mana=31)],                 # 31：flagged
            [decision(label=0, seat=1, mana=5), decision(label=0, seat=2, mana=6)],   # 不 flag
        ])
        w = B.waste_weights(s, [self.tmp_path.joinpath("w.ls5").name], manifest, 0.25)
        np.testing.assert_array_equal(w[s.game == 0], np.float32(0.25))
        np.testing.assert_array_equal(w[s.game == 1], np.float32(1.0))

    def test_a_manifest_without_flags_gives_no_weight_array(self):
        s, manifest = self.sample_and_manifest([[decision(label=0, seat=1, mana=5)]])
        self.assertIsNone(B.waste_weights(s, ["w.ls5"], manifest, 0.25))

    def test_files_the_manifest_does_not_name_are_untouched(self):
        s, manifest = self.sample_and_manifest([[decision(label=0, seat=1, mana=31)]])
        self.assertIsNone(B.waste_weights(s, ["other.ls5"], manifest, 0.25))

    def test_a_stale_manifest_is_refused(self):
        s, manifest = self.sample_and_manifest([
            [decision(label=0, seat=1, mana=31)],
            [decision(label=0, seat=1, mana=5)],
        ])
        manifest["files"]["w.ls5"]["records"] = manifest["files"]["w.ls5"]["records"][:1]   # 少了一局：过时
        with self.assertRaises(ValueError) as caught:
            B.waste_weights(s, ["w.ls5"], manifest, 0.25)
        self.assertIn("w.ls5", str(caught.exception))


if __name__ == "__main__":
    unittest.main()
