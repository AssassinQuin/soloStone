"""search_value 读侧的测试：搜索自博弈座位的根值落在决策头的 value 字段（写侧是 SamplesProof 逐决定对拍的事），
「跑过搜索」的凭据是答案是访问次数（label == -2）——只有搜索座位这么答，所以读侧拿 -2 当开关、
其余决策一律 nan（老师、重演转换、网络自己出手的记录 value 是别家语义，不冒充搜索值）。
格式 5 起拒答过的决定（质量块 q_flags 带四类拒答、填充或退回）也是 nan，有效访问数同样对它置 None。
这里用独立的小字节写入器（格式 5 的排法，对齐 test_train.write_samples）造决定：
搜索过的、搜索了但没访问出的（回退）、拒答过的、老师判下标的、换牌的；两条装载路（解码进内存、磁盘缓存）读数一致。"""
import gc
import os
import struct
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

import numpy as np  # noqa: E402
from league_case import LeagueCase  # noqa: E402
from league.train import samples as S  # noqa: E402   torch-free（test_train.py 也是无条件先导它）

VOCAB = [f"CARD_{i:02d}" for i in range(8)]
TAG = "search-value-test"
TEST_CACHE = None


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


def decision(*, label, value, kind=1, visits=None, seat=1, turn=5, hand=2, mine=1, theirs=1, counts=2, actions=2, seed=0,
             q=(0,) * 8):
    """一个决定：状态行 n = 18 固定 + 1 激活 + 手牌 + 我的随从 + 对方的随从 + 计数；动作单独 actions 行；
    rollouts 0（这一测不往后模拟）。q 是格式 5 的质量块（q_flags 加 7 个计数），缺省全 0。"""
    rows = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
    rng = np.random.default_rng(seed)
    return dict(seat=seat, turn=turn, kind=kind, label=label, phase=3, value=value, hand=hand, mine=mine,
                theirs=theirs, counts=counts, actions=actions, visits=visits, q=q,
                cards=rng.integers(-1, len(VOCAB), (rows, 2)), decks=np.full(rows, -1),
                nums=rng.integers(-100, 1000, (rows, S.WIDTH)),
                acards=rng.integers(-1, len(VOCAB), (actions, 2)), anums=rng.integers(-100, 1000, (actions, S.WIDTH)))


def write_ls5(path, decisions):
    """照 solostone-samples/5 写一份一局的小文件：头（词表、空原型表、说明）、一局、文件尾。
    决定的排法：头 13 个数接 8 个 int 的质量块、状态行块（行数 int 加四列）、动作块（行数 int 加三列）、
    答案 -2 的尾巴带访问次数。"""
    out = bytearray(S.MAGIC)
    out += struct.pack("<ii", S.WIDTH, len(VOCAB))
    for name in VOCAB:
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
    out += struct.pack("<i", 0)                                            # 原型词表空
    raw = TAG.encode("utf-8")
    out += bytes([len(raw)]) + raw
    out += struct.pack("<iiiii", 0, 1, 1, 12, len(decisions))              # 序号、打完、赢家、回合数、决定数
    out += struct.pack("<ii", -1, -1)                                      # 原型对
    out += struct.pack(f"<{S.PROFILE_LEN}h", *range(S.PROFILE_LEN))        # 我的画像
    out += struct.pack("<8i", *range(8))                                   # 每局统计
    out += struct.pack("<ii", 7, 1)                                        # 种子、先手
    out += bytes([0, 0])                                                   # 两边的牌表号（空串）
    out += struct.pack("<i", 0)                                            # 终局痕迹 0 对
    out += struct.pack("<i", len(decisions))
    for index, d in enumerate(decisions):
        out += struct.pack("<iiiiiifiiiiii", index, d["seat"], d["turn"], d["kind"], d["label"], d["phase"], d["value"],
                           d["hand"], d["mine"], d["theirs"], d["counts"], d["actions"], 0)
        out += struct.pack("<I7i", *d["q"])                                # 格式 5 的质量块
        rows = len(d["cards"])
        out += struct.pack("<i", rows)                                     # 状态行块的行数
        out += struct.pack(f"<{rows}i", *d["cards"][:, 0].tolist())
        out += struct.pack(f"<{rows}i", *d["cards"][:, 1].tolist())
        out += struct.pack(f"<{rows}i", *d["decks"].tolist())
        out += struct.pack(f"<{rows * S.WIDTH}h", *d["nums"].reshape(-1).tolist())
        out += struct.pack("<i", d["actions"])                             # 动作块的行数
        out += struct.pack(f"<{d['actions']}i", *d["acards"][:, 0].tolist())
        out += struct.pack(f"<{d['actions']}i", *d["acards"][:, 1].tolist())
        out += struct.pack(f"<{d['actions'] * S.WIDTH}h", *d["anums"].reshape(-1).tolist())
        if d["label"] == -2:
            visits = d["visits"]
            out += struct.pack("<i", len(visits)) + struct.pack(f"<{len(visits)}i", *visits)
    out += struct.pack("<8i", -1, 0, 0, 1, len(decisions), 0, 0, 0)        # 文件尾：没打完、抛了、局数、决定数、
    out += struct.pack("<2q", 0, 0)                                        # 往后模拟、其中崩了、没打完、两个毫秒
    path.write_bytes(out)


def four_decisions():
    """五种决定各一条：搜索过的（根值 0.62，10 次尝试全部回传）、搜索了但没访问出的（两次尝试都进死路，回退，nan）、
    拒答过的（两次尝试停在拒答叶，根值 0.55 是残缺树的均值，不当目标）、老师判下标的（value 是别家语义）、
    换牌的（留位掩码答案）。"""
    return [
        decision(label=-2, value=0.62, visits=[3, 0, 7], turn=5, actions=3, seed=1, q=(0, 10, 10, 0, 0, 0, 0, 0)),
        decision(label=-2, value=float("nan"), visits=[0, 0], turn=7, seed=2,
                 q=(S.Q_FALLBACK | S.Q_DEAD_END, 2, 0, 0, 0, 0, 2, 0)),
        decision(label=-2, value=0.55, visits=[4, 2], turn=8, seed=5,
                 q=(S.Q_REFUSED_LEAF, 8, 6, 2, 0, 0, 0, 0)),
        decision(label=1, value=0.9, turn=9, seed=3),
        decision(label=0b101, value=float("nan"), kind=0, turn=0, hand=3, mine=0, theirs=0, counts=0, actions=0, seed=4),
    ]


class SearchValue(LeagueCase):
    def setUp(self):
        super().setUp()
        self.path = self.tmp_path / "a.ls5"
        write_ls5(self.path, four_decisions())

    def test_search_decisions_carry_the_root_value_and_the_rest_is_nan(self):
        s = S.load([self.path], cache=False)
        expected = np.array([0.62, np.nan, np.nan, np.nan, np.nan], dtype=np.float32)
        out = s.search_value()
        self.assertEqual(out.dtype, np.float32)
        np.testing.assert_array_equal(out, expected)
        # 头里的 value 照旧原样（0.9 是老师路的记录值，0.55 是拒答决定的记录值）：nan 是 -2 和拒答两关筛出来的，不是 value 丢了。
        self.assertEqual(int((s.label == -2).sum()), 3)
        self.assertEqual(s.value[0], np.float32(0.62))
        self.assertEqual(s.value[2], np.float32(0.55))
        self.assertEqual(s.value[3], np.float32(0.9))

    def test_refused_decisions_give_up_their_visits(self):
        """refused() 按质量块的旗标判：回退（死路填充）和拒答叶为真，干净的搜索为假；有效访问数对它们置 None。"""
        s = S.load([self.path], cache=False)
        np.testing.assert_array_equal(s.refused(), [False, True, True, False, False])
        np.testing.assert_array_equal(s.refused([2, 4, 2]), [True, False, True])
        self.assertEqual(s.q_attempts.tolist(), [10, 2, 8, 0, 0])
        self.assertEqual(s.q_completed.tolist(), [10, 0, 6, 0, 0])
        self.assertEqual(s.q_refused.tolist(), [0, 0, 2, 0, 0])
        self.assertEqual(s.q_dead.tolist(), [0, 2, 0, 0, 0])
        effective = s.effective_visits()
        np.testing.assert_array_equal(effective[0], [3, 0, 7])
        self.assertIsNone(effective[1])
        self.assertIsNone(effective[2])
        # 没有质量块的手工 Samples 一律不算拒答
        bare = S.Samples.__new__(S.Samples)
        bare.q_flags = None
        bare.label = np.zeros(3, dtype=np.int32)
        np.testing.assert_array_equal(bare.refused(), [False, False, False])
        np.testing.assert_array_equal(bare.refused([1, 0]), [False, False])

    def test_a_non_conserving_quality_block_is_refused_at_load(self):
        """质量块不守恒（尝试数 != 回传 + 拒答 + 填充 + 作废）的文件不装载：和结构错误一样响亮。"""
        bad = four_decisions()
        bad[0]["q"] = (0, 11, 10, 0, 0, 0, 0, 0)
        write_ls5(self.path, bad)
        with self.assertRaisesRegex(ValueError, "quality block"):
            S.load([self.path], cache=False)

    def test_the_cached_and_decoded_readings_agree(self):
        """缓存来的（value、label 走小数组列）和解码进内存的读数一致：同一份文件两条路逐位相同。"""
        decoded = S.load([self.path], cache=False).search_value()
        cached = S.load([self.path], cache=True).search_value()
        self.assertIsNotNone(cached)
        np.testing.assert_array_equal(cached, decoded)
        self.assertEqual(cached.dtype, np.float32)
        np.testing.assert_array_equal(S.load([self.path], cache=True).refused(), [False, True, True, False, False])


if __name__ == "__main__":
    unittest.main()
