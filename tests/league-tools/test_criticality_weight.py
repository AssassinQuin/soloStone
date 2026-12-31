"""关键度加权（round-7 感知计划任务 2）的测试：batches.py 顶上就 import torch，这几个纯 numpy 函数的测试不为此
拉进 torch——用 ast 从 batches.py 源码里按名字摘出函数、单独编译执行，测的就是提交的那份源码；执行环境只给
np 和 S，函数体引了别的东西在这里当场炸。cli 的接线（旗标缺省 0、相乘合成、fit 记录）在没 torch 的 Python 里
import 不了，按源码文本断言。"""
import ast
import math
import sys
import unittest
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

import numpy as np  # noqa: E402
from league_case import LeagueCase  # noqa: E402
from league.train import samples as S  # noqa: E402   torch-free（test_train.py 也是无条件先导它）

BATCHES = Path(__file__).resolve().parents[2] / "tools" / "league" / "train" / "batches.py"
CLI = Path(__file__).resolve().parents[2] / "tools" / "league" / "train" / "cli.py"


def pure(name: str):
    """按名字摘出 batches.py 里的一个函数并独立执行。"""
    tree = ast.parse(BATCHES.read_text(encoding="utf-8"))
    found = [node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name == name]
    assert found, f"{name} is not defined in {BATCHES}"
    space = {"np": np, "S": S}
    exec(compile(ast.Module(body=found, type_ignores=[]), str(BATCHES), "exec"), space)
    return space[name]


def samples_with_visits(rows, ragged=True):
    """只带 visits 列的 Samples 鸭子替身（criticality_weights 只读 s.visits 和它的长度）。
    ragged=True 走缓存路径的 S.Ragged，False 走解码进内存的 object 数组——两条读法都要对。"""
    widths = [0 if row is None else len(row) for row in rows]
    offset = np.concatenate([[0], np.cumsum(widths)]).astype(np.int64)
    present = [np.asarray(row, dtype=np.int32) for row in rows if row is not None]
    data = np.concatenate(present) if present else np.zeros(0, dtype=np.int32)
    column = S.Ragged(data, offset, np.asarray([row is not None for row in rows]))
    if not ragged:
        column = np.array([None if row is None else np.asarray(row, dtype=np.int32) for row in rows], dtype=object)
    return SimpleNamespace(visits=column, decisions=len(rows))


def hand_crit(row):
    """测试自己的一把熵算法，特意用 log2（实现取自然底）：两边对上了就同时钉住「归一化熵与对数底无关」。"""
    row = np.asarray(row, dtype=np.float64)
    if len(row) == 1:
        return 1.0                                    # 一个动作没有均匀可言：全压它，crit=1
    p = row[row > 0] / row.sum()
    return 1.0 - float(-(p * np.log2(p)).sum()) / math.log2(len(row))


class CriticalityWeights(LeagueCase):
    def test_crit_of_the_three_planned_rows(self):
        """计划的 3 决策样本：[1,1,1,1] 全均匀 crit 0；[10,0,0,0] 全压一个动作 crit 1；[6,2,1,1] 归一化熵
        1.57095/2，crit 0.21452——计划草稿手估的 ~0.19 偏了，这里按公式钉住准确值。α=1 的输出是 raw=1+crit
        整批归一到均值 1 的结果，和测试按同一公式独立算出的期望全列比。"""
        rows = [[1, 1, 1, 1], [10, 0, 0, 0], [6, 2, 1, 1]]
        raw = np.array([1.0 + hand_crit(row) for row in rows])
        expected = raw / raw.mean()
        out = pure("criticality_weights")(samples_with_visits(rows), 1.0)
        np.testing.assert_allclose(out, expected, rtol=1e-6)
        self.assertAlmostEqual(hand_crit([6, 2, 1, 1]), 0.2145247, places=6)   # 草稿的 ~0.19 改钉准确值
        self.assertEqual(np.argsort(out).tolist(),
                         np.argsort([hand_crit(row) for row in rows]).tolist())     # 权重序 = crit 序（逐元同秩）

    def test_alpha_one_renormalises_to_mean_one(self):
        rows = [[2, 6], [8, 0], [3, 3, 2], None]
        out = pure("criticality_weights")(samples_with_visits(rows), 1.0)
        self.assertAlmostEqual(float(out.mean()), 1.0, places=6)
        np.testing.assert_allclose(out, np.array([1 + hand_crit(r) if r is not None else 1.0 for r in rows]) /
                                   np.mean([1 + hand_crit(r) if r is not None else 1.0 for r in rows]), rtol=1e-6)

    def test_alpha_zero_is_bitwise_all_ones(self):
        """α=0 是「关」：不管输入多脏都逐位返回 1（不是近似全 1）。"""
        out = pure("criticality_weights")(samples_with_visits([[10, 0, 0, 0], None, [0, 0], [7, 1]]), 0.0)
        self.assertEqual(out.dtype, np.float32)
        self.assertTrue((out == 1.0).all())

    def test_absent_and_zero_sum_visits_are_crit_zero_and_single_action_is_one(self):
        """没有访问串（None）和访问和为 0 的决策 crit=0（raw 权重留在 1）；只有一个动作的访问串 crit=1。
        raw=[1,2,1]，均值 5/3，归一后 [0.6,1.2,0.6]。"""
        out = pure("criticality_weights")(samples_with_visits([None, [4, 0], [0, 0], [5], [2, 6]]), 1.0)
        raw = np.array([1.0, 2.0, 1.0, 2.0, 1.0 + hand_crit([2, 6])])
        np.testing.assert_allclose(out, raw / raw.mean(), rtol=1e-6)

    def test_negative_visits_are_a_loud_error(self):
        with self.assertRaises(ValueError):
            pure("criticality_weights")(samples_with_visits([[3, -1]]), 1.0)

    def test_the_cache_and_decoded_readings_agree(self):
        rows = [[1, 1, 1, 1], [10, 0, 0, 0], [6, 2, 1, 1], None]
        ragged = pure("criticality_weights")(samples_with_visits(rows, ragged=True), 0.5)
        decoded = pure("criticality_weights")(samples_with_visits(rows, ragged=False), 0.5)
        np.testing.assert_array_equal(ragged, decoded)


class MergeWeights(LeagueCase):
    def test_merge_multiplies_and_passthrough(self):
        """残差降权和关键度加权相乘合成：两条语义都保留；一道关着原样返回另一道；两道都关返回 None（不给权重
        数组，训练走老路）。"""
        merge = pure("merge_weights")
        base = np.array([1.0, 0.5, 1.0, 1.0], dtype=np.float32)
        crit = np.array([0.8, 1.6, 0.8, 1.2], dtype=np.float32)
        np.testing.assert_allclose(merge(base, crit), base * crit)
        self.assertIsNone(merge(None, None))
        np.testing.assert_array_equal(merge(base, None), base)     # 关键度关：残差路逐位原样
        np.testing.assert_array_equal(merge(None, crit), crit)

    def test_merge_composes_the_real_criticality_output(self):
        criticality, merge = pure("criticality_weights"), pure("merge_weights")
        rows = [[1, 1, 1, 1], [10, 0, 0, 0], [6, 2, 1, 1]]
        base = np.array([1.0, 0.5, 1.0], dtype=np.float32)
        crit = criticality(samples_with_visits(rows), 1.0)
        np.testing.assert_allclose(merge(base, crit), base * crit, rtol=1e-6)


class CliWiring(LeagueCase):
    def test_the_flag_defaults_off_and_the_fit_record_carries_it(self):
        """cli 没法在没 torch 的 Python 里 import，按源码钉住三处接线：旗标缺省 0.0（整段跳过，不给权重数组，
        训练一个数字不变）；合成走 merge_weights（相乘，不是替换）；fit_record 记 alpha。"""
        src = CLI.read_text(encoding="utf-8")
        flag = next(line for line in src.splitlines() if '"--criticality-weight"' in line)
        self.assertIn("default=0.0", flag)
        src = CLI.with_name("fitting.py").read_text(encoding="utf-8")
        self.assertIn("B.merge_weights(sample_w, crit_w)", src)
        self.assertIn('"criticality alpha"', src)


if __name__ == "__main__":
    unittest.main()
