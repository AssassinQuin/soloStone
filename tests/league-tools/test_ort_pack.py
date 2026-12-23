"""ort_pack(tools/league/ort_pack.py)的测试：极小 ONNX（两个 Gemm 串一个 Softmax，敏感算子当 fp32 对照）转出的
fp16 旁挂文件能被 onnxruntime 装载、输出对 fp32 在 2e-2 内、输入文件逐字节不动；权重与 fp16 链路改型、
Softmax 一带保留 fp32 的结构断言；同名输出与二次转换被拒绝。onnx/onnxruntime 缺的 Python 里整组跳过。"""
import sys
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
TOOLS = HERE.parents[1] / "tools"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

_MISSING = "onnx 和 onnxruntime 都不在这个 Python 里（训练 venv 有）"
try:
    import numpy as np
    import onnx
    from onnx import TensorProto, helper, numpy_helper
    import onnxruntime
    from league import ort_pack
except ImportError as exc:
    np = onnx = onnxruntime = ort_pack = None
    _MISSING = f"依赖装不上（{exc}）"

SEED = 7


def build_model():
    """极小网络：Gemm→Gemm→Softmax。两个 Gemm 相邻（验「矩阵乘链留 fp16」），Softmax 是敏感算子对照（应保 fp32）。"""
    rng = np.random.default_rng(SEED)
    # transB=1 的 Gemm 权重是 [out, in]（torch Linear 的原样）：8 进 16 出接 16 进 8 出。
    w1 = (rng.standard_normal((16, 8)) * 0.3).astype(np.float32)
    b1 = (rng.standard_normal(16) * 0.1).astype(np.float32)
    w2 = (rng.standard_normal((8, 16)) * 0.3).astype(np.float32)
    b2 = (rng.standard_normal(8) * 0.1).astype(np.float32)
    init = [numpy_helper.from_array(t, name) for t, name in ((w1, "w1"), (b1, "b1"), (w2, "w2"), (b2, "b2"))]
    graph = helper.make_graph(
        [helper.make_node("Gemm", ["x", "w1", "b1"], ["h"], name="gemm1", transB=1),
         helper.make_node("Gemm", ["h", "w2", "b2"], ["s"], name="gemm2", transB=1),
         helper.make_node("Softmax", ["s"], ["p"], name="softmax")],
        "tiny",
        [helper.make_tensor_value_info("x", TensorProto.FLOAT, [4, 8])],
        [helper.make_tensor_value_info("p", TensorProto.FLOAT, [4, 8])],
        init)
    return helper.make_model(graph, opset_imports=[helper.make_opsetid("", 13)])


def find(model, name):
    return next(node for node in model.graph.node if node.name == name)


@unittest.skipIf(ort_pack is None, _MISSING)
class OrtPackFp16Test(unittest.TestCase):
    def convert(self, tmp):
        src, out = Path(tmp) / "aligned.onnx", Path(tmp) / "aligned.fp16.onnx"
        onnx.save(build_model(), str(src))
        return src, out, src.read_bytes()

    def test_output_loads_in_ort_and_stays_within_the_gate(self):
        with tempfile.TemporaryDirectory() as tmp:
            src, out, before = self.convert(tmp)
            self.assertEqual(ort_pack.fp16(str(src), str(out)), 0)
            self.assertEqual(src.read_bytes(), before)          # 输入文件逐字节不动
            loaded = onnx.load(str(out))                        # 结构先过 checker（fp16() 里已查过一次）
            onnx.checker.check_model(loaded)
            x = np.random.default_rng(SEED + 1).standard_normal((4, 8)).astype(np.float32) * 2.0
            feeds = {"x": x}
            ref = onnxruntime.InferenceSession(str(src), providers=["CPUExecutionProvider"]).run(["p"], feeds)[0]
            try:
                got = onnxruntime.InferenceSession(str(out), providers=["CPUExecutionProvider"]).run(["p"], feeds)[0]
            except RuntimeError as exc:     # 这个 ORT 的 CPU EP 跑不了 fp16 图：数值闸归容器训练 venv，这里明说跳过
                self.skipTest(f"CPUExecutionProvider cannot run this fp16 graph here ({exc}); the numeric gate belongs to the training venv")
            gap = float(np.abs(ref.astype(np.float64) - got).max())
            self.assertLessEqual(gap, 2e-2)                     # 计划 §1.1 的闸门值
            self.assertGreater(gap, 0.0)                        # 真的转了精度，不是原样拷贝

    def test_structure_weights_fp16_sensitive_ops_stay_fp32(self):
        with tempfile.TemporaryDirectory() as tmp:
            src, out, _ = self.convert(tmp)
            ort_pack.fp16(str(src), str(out))
            model = onnx.load(str(out))
            graph = model.graph
            inits = {init.name: init for init in graph.initializer}
            self.assertEqual({n for n, t in inits.items() if t.data_type == TensorProto.FLOAT16}, {"w1", "b1", "w2", "b2"})
            self.assertEqual(find(model, "gemm1").input[0], "x_to_fp16_1")                 # 图输入补进侧 Cast
            self.assertEqual(find(model, "gemm1").output[0], "h")                          # 矩阵乘链（gemm1→gemm2）留 fp16，无出侧 Cast
            self.assertEqual(find(model, "gemm2").input[0], "h")
            cast = next(n for n in graph.node if n.op_type == "Cast" and n.output[0] == "s")
            self.assertEqual(next(a.i for a in cast.attribute if a.name == "to"), int(TensorProto.FLOAT))  # gemm2 出侧回 fp32
            self.assertEqual(find(model, "softmax").input[0], "s")                         # Softmax 原样，喂的是 fp32
            self.assertEqual(find(model, "softmax").output[0], "p")
            self.assertEqual(graph.input[0].type.tensor_type.elem_type, TensorProto.FLOAT)  # 图输入/输出声明不变：C# 照旧喂读 float
            self.assertEqual(graph.output[0].type.tensor_type.elem_type, TensorProto.FLOAT)
            self.assertEqual(sum(n.op_type == "Softmax" for n in graph.node), 1)

    def test_refuses_same_path_and_second_conversion(self):
        with tempfile.TemporaryDirectory() as tmp:
            src, out, before = self.convert(tmp)
            with self.assertRaises(SystemExit):                 # 输入输出同路径：拒绝，输入不动
                ort_pack.fp16(str(src), str(src))
            self.assertEqual(src.read_bytes(), before)
            ort_pack.fp16(str(src), str(out))
            with self.assertRaises(SystemExit):                 # 已带 fp16 权重的文件不转第二遍
                ort_pack.fp16(str(out), str(Path(tmp) / "again.fp16.onnx"))

    def test_unsorted_input_graph_comes_out_sorted(self):
        # torch 导出的节点顺序不保证严格拓扑（checker 不查原文件）；消费节点排在生产者前面也要转出有序产物。
        with tempfile.TemporaryDirectory() as tmp:
            model = build_model()
            nodes = model.graph.node
            nodes.add().CopyFrom(nodes[2])                      # Softmax（消费 Gemm2 的输出）挪到最前
            del nodes[3]
            src, out = Path(tmp) / "aligned.onnx", Path(tmp) / "aligned.fp16.onnx"
            onnx.save(model, str(src))
            self.assertEqual(ort_pack.fp16(str(src), str(out)), 0)
            loaded = onnx.load(str(out))
            onnx.checker.check_model(loaded)                    # 乱序进、有序出：checker 在落盘路径上本来就会查


if __name__ == "__main__":
    unittest.main()
