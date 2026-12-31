"""search_action_values 读侧的测试：逐动作搜索均值是 -2 决定访问段后面的可选尾巴（写侧 SOLOSTONE_RECORD_Q 门控，
sim/league/Sampling.cs；门关的写侧字节逐位不变由 SamplesProof 钉——Python 造不出 C# 写侧的字节）。
尾巴的认段：访问段开头的个数把整段数完——个数正好是动作数是老形状；2×动作数 + 1 且哨兵 -1 在访问数之后是
开了均值的形状（访问数非负，-1 不可能是访问数）。这里用独立的小字节写入器（格式 5 的排法，对齐
test_samples_search_value.write_ls5）造四种决定各一条的两种文件——老形状（门关）和带均值段（门开），断言：
(a) 老形状照旧读：visits 一字不差、means 全 None、measure 的均值计数是 0（门关文件读侧零变化）；
(b) 均值段读回来逐位一致（NaN 含在内），visits 裁回动作数那么多，解码进内存和磁盘缓存两条装载路一致；
(c) 不调新派生的旧读路（label、value、outcome、row_kinds、动作行、策略目标用的归一化 visits）对门开文件照常工作；
哨兵坏了（不是 -1）读侧拒绝。"""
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
TAG = "action-values-test"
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


def bits(values):
    """float32 数组的 int32 位型：均值要逐位一致（NaN 的位型也含在内）。"""
    return np.asarray(values, dtype=np.float32).view(np.int32)


def decision(*, label, value, kind=1, visits=None, means=None, seat=1, turn=5, hand=2, mine=1, theirs=1, counts=2,
             actions=2, seed=0, q=(0,) * 8):
    """一个决定：状态行 n = 18 固定 + 1 激活 + 手牌 + 我的随从 + 对方的随从 + 计数；动作单独 actions 行；
    rollouts 0（这一测不往后模拟）；means 是逐动作均值（None = 门关形状的尾巴）；q 是格式 5 的质量块（缺省全 0）。"""
    rows = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
    rng = np.random.default_rng(seed)
    return dict(seat=seat, turn=turn, kind=kind, label=label, phase=3, value=value, hand=hand, mine=mine,
                theirs=theirs, counts=counts, actions=actions, visits=visits, means=means, q=q,
                cards=rng.integers(-1, len(VOCAB), (rows, 2)), decks=np.full(rows, -1),
                nums=rng.integers(-100, 1000, (rows, S.WIDTH)),
                acards=rng.integers(-1, len(VOCAB), (actions, 2)), anums=rng.integers(-100, 1000, (actions, S.WIDTH)))


def write_ls5(path, decisions):
    """照 solostone-samples/5 写一份一局的小文件：头（词表、空原型表、说明）、一局、文件尾。
    决定的排法：头 13 个数接 8 个 int 的质量块、状态行块（行数 int 加四列）、动作块（行数 int 加三列）；答案 -2 的
    尾巴带访问段——个数把整段数完：means 是 None 是老形状（只有访问数），给了是门开的形状（访问数、哨兵 -1、每个动作
    一个 float）。"""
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
            visits, means = d["visits"], d.get("means")
            if means is None:
                out += struct.pack("<i", len(visits)) + struct.pack(f"<{len(visits)}i", *visits)
            else:
                out += struct.pack("<i", len(visits) + 1 + len(means))
                out += struct.pack(f"<{len(visits)}i", *visits)
                out += struct.pack("<i", -1)
                out += struct.pack(f"<{len(means)}f", *means)
    out += struct.pack("<8i", -1, 0, 0, 1, len(decisions), 0, 0, 0)        # 文件尾：没打完、抛了、局数、决定数、
    out += struct.pack("<2q", 0, 0)                                        # 往后模拟、其中崩了、没打完、两个毫秒
    path.write_bytes(out)


def four_decisions(means=False):
    """四种决定各一条：搜索过的（根值 0.62，3 个动作，10 次尝试全部回传）、搜索了但没访问出的（两次尝试都进死路，
    回退，nan，2 个动作）、老师判下标的（value 是别家语义）、换牌的（留位掩码答案）。means=True 时两个 -2 决定带
    均值段（回退照实写全 NaN：没访问过就是没访问过），另加一个唯一合法动作的 -2（均值 [nan]，覆盖 2×1+1 的段长）。"""
    out = [
        decision(label=-2, value=0.62, visits=[3, 0, 7], turn=5, actions=3, seed=1, q=(0, 10, 10, 0, 0, 0, 0, 0),
                 means=[0.4, float("nan"), 0.9] if means else None),
        decision(label=-2, value=float("nan"), visits=[0, 0], turn=7, seed=2,
                 q=(S.Q_FALLBACK | S.Q_DEAD_END, 2, 0, 0, 0, 0, 2, 0),
                 means=[float("nan"), float("nan")] if means else None),
        decision(label=1, value=0.9, turn=9, seed=3),
        decision(label=0b101, value=float("nan"), kind=0, turn=0, hand=3, mine=0, theirs=0, counts=0, actions=0, seed=4),
    ]
    if means:
        out.append(decision(label=-2, value=float("nan"), visits=[1], turn=11, actions=1, seed=5, q=(0, 1, 1, 0, 0, 0, 0, 0),
                            means=[float("nan")]))
    return out


class ActionValues(LeagueCase):
    def setUp(self):
        super().setUp()
        self.plain = self.tmp_path / "plain.ls5"       # 门关形状（老尾巴）
        self.gated = self.tmp_path / "gated.ls5"       # 门开形状（访问数、哨兵 -1、逐动作均值）
        write_ls5(self.plain, four_decisions())
        write_ls5(self.gated, four_decisions(means=True))

    # (a) 门关的文件读侧零变化：visits 一字不差，均值全是 None，measure 的均值计数是 0。
    def test_gate_off_file_reads_exactly_as_before(self):
        s = S.load([self.plain], cache=False)
        self.assertEqual([row.tolist() if row is not None else None for row in s.visits], [[3, 0, 7], [0, 0], None, None])
        self.assertEqual([row for row in s.search_action_values()], [None] * 4)
        self.assertEqual(int(S.measure(self.plain)["ameans"]), 0)
        self.assertEqual(int(S.measure(self.plain)["visits"]), 5)

    # (b) 门开的文件：均值段读回来逐位一致（NaN 含在内），visits 裁回动作数那么多；两条装载路一致。
    def test_gate_on_file_restores_the_means_bit_for_bit(self):
        expected = [np.array([0.4, np.nan, 0.9], dtype=np.float32),
                    np.array([np.nan, np.nan], dtype=np.float32),
                    None, None,
                    np.array([np.nan], dtype=np.float32)]
        for cached in (False, True):
            s = S.load([self.gated], cache=cached)
            values = [row if row is None else np.asarray(row, dtype=np.float32) for row in s.search_action_values()]
            self.assertEqual(len(values), 5, f"cache={cached}")
            for got, want in zip(values, expected):
                if want is None:
                    self.assertIsNone(got, f"cache={cached}")
                else:
                    self.assertEqual(got.dtype, np.float32, f"cache={cached}")
                    np.testing.assert_array_equal(bits(got), bits(want), err_msg=f"cache={cached}")
            # visits 是裁干净的访问数，不是带哨兵和均值的整段。
            self.assertEqual([row.tolist() if row is not None else None for row in s.visits],
                             [[3, 0, 7], [0, 0], None, None, [1]], f"cache={cached}")
            self.assertEqual(int(S.measure(self.gated)["ameans"]), 6, f"cache={cached}")
        decoded = S.load([self.gated], cache=False).search_action_values()
        cached = S.load([self.gated], cache=True).search_action_values()
        for a, b in zip(decoded, cached):
            if a is None:
                self.assertIsNone(b)
            else:
                np.testing.assert_array_equal(bits(np.asarray(a)), bits(np.asarray(b)))

    # (b) 的另一半：门开文件上 search_value 照旧（根值不受均值段影响），根值 0.62 只落在搜索过的决定上。
    def test_search_value_unchanged_on_gate_on_files(self):
        s = S.load([self.gated], cache=False)
        np.testing.assert_array_equal(s.search_value(), np.array([0.62, np.nan, np.nan, np.nan, np.nan], dtype=np.float32))

    # (c) 旧读路对门开文件照常工作：不调 search_action_values 的话，各列、往后模拟结果、路线用的行种类和
    # 策略目标用的「归一化 visits 分布」都是老语义（visits 是裁干净的访问数）。
    def test_the_old_read_path_works_on_gate_on_files(self):
        s = S.load([self.gated], cache=False)
        self.assertEqual(list(s.label), [-2, -2, 1, 0b101, -2])
        self.assertEqual(s.value[0], np.float32(0.62))
        np.testing.assert_array_equal(s.outcome(), [1.0, 1.0, 1.0, 1.0, 1.0])       # 赢了的一局
        self.assertEqual(list(s.astart), [0, 3, 5, 7, 7, 8])
        self.assertEqual(len(s.row_kinds()), len(s.card))
        visits = np.asarray(s.visits[0], dtype=np.float64)
        np.testing.assert_allclose(visits / visits.sum(), [0.3, 0.0, 0.7], rtol=0, atol=1e-12)

    # 哨兵坏了（个数对、-1 不在）读侧拒绝：认段靠个数与哨兵，不是信任。
    def test_a_broken_sentinel_is_refused(self):
        raw = bytearray(self.gated.read_bytes())
        raw[len(raw) - 48 - 4 - 4] = 0              # 最后一条 -2 决定（唯一合法动作，1 个均值）的哨兵槽：文件尾 48 字节在前
        broken = self.tmp_path / "broken.ls5"
        broken.write_bytes(raw)
        with self.assertRaises(ValueError):
            S.load([broken], cache=False)

    # 个数既不是动作数也不是 2×动作数 + 1 的尾巴同样拒绝（不是这个写法写出来的）。
    def test_an_unknown_tail_shape_is_refused(self):
        raw = bytearray(self.gated.read_bytes())
        at = len(raw) - 48 - (4 + 4 + 4 + 4)        # 最后一条 -2 决定（唯一合法动作）尾巴的个数槽：访问 1 个 + 哨兵 + 均值 1 个
        struct.pack_into("<i", raw, at, 5)
        broken = self.tmp_path / "shaped.ls5"
        broken.write_bytes(raw)
        with self.assertRaises(ValueError):
            S.load([broken], cache=False)


if __name__ == "__main__":
    unittest.main()
