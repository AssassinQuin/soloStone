"""生成 proof 用的最小 ONNX 模型（tests/league-tools/data/tiny-policy.onnx）。

它的输入输出和训练器导出的模型一样（名字、形状见 sim/league/NeuralPolicy.cs），里面没有网络：
每个动作行的分数就是那个动作的种类编号（所以它总挑种类编号最大的那个动作），报的胜率恒为 0.5，换牌时手牌每一行都留，
「没见过的卡」数的是 card 等于 -2 的行（永远是 0）。league-neural-policy 用它钉住模拟器这一边的接线：
输入怎么摆、输出怎么读、只在动作行里挑、换牌怎么合成一个决定、不硬答的时候退回贪心。

用法：python tools/league/train/fixture.py [输出文件]。要用装了 onnx 的环境（训练用的虚拟环境里就有）。
"""
from __future__ import annotations

import pathlib
import sys

import numpy as np
import onnx
from onnx import TensorProto, helper, numpy_helper

ROWS = 196   # NeuralPolicy.Rows = Observation.MaxRows（头部 10 行 + 激活计数 1 行后的段齐了）
WIDTH = 16   # Observation.Width


def build() -> onnx.ModelProto:
    batch, rows = "batch", "rows"
    inputs = [
        helper.make_tensor_value_info("card", TensorProto.INT64, [batch, rows]),
        helper.make_tensor_value_info("card2", TensorProto.INT64, [batch, rows]),
        helper.make_tensor_value_info("deck", TensorProto.INT64, [batch, rows]),
        helper.make_tensor_value_info("num", TensorProto.FLOAT, [batch, rows, WIDTH]),
        helper.make_tensor_value_info("kind", TensorProto.INT64, [batch, rows]),
        helper.make_tensor_value_info("valid", TensorProto.FLOAT, [batch, rows]),
        helper.make_tensor_value_info("is_action", TensorProto.FLOAT, [batch, rows]),
    ]
    outputs = [
        helper.make_tensor_value_info("logits", TensorProto.FLOAT, [batch, rows]),
        helper.make_tensor_value_info("value", TensorProto.FLOAT, [batch]),
        helper.make_tensor_value_info("keep", TensorProto.FLOAT, [batch, 10]),
        helper.make_tensor_value_info("unseen", TensorProto.INT64, [batch]),
    ]

    def constant(name: str, dtype, value) -> onnx.TensorProto:
        return numpy_helper.from_array(np.array(value, dtype=dtype), name)

    initialisers = [
        constant("slot0", np.int64, 0), constant("row0", np.int64, 0), constant("zero", np.float32, 0.0),
        constant("half", np.float32, 0.5), constant("one", np.float32, 1.0), constant("never", np.int64, -2),
        constant("starts", np.int64, [10]), constant("ends", np.int64, [20]), constant("axes", np.int64, [1]),
        constant("axis1", np.int64, [1]),
    ]
    nodes = [
        helper.make_node("Gather", ["num", "slot0"], ["kind_code"], axis=2),          # [批, 行]：每一行第 0 格（动作的种类）
        helper.make_node("Mul", ["kind_code", "is_action"], ["logits"]),               # 不是动作行就是 0
        helper.make_node("Gather", ["logits", "row0"], ["row_value"], axis=1),         # [批]
        helper.make_node("Mul", ["row_value", "zero"], ["zeroed"]),
        helper.make_node("Add", ["zeroed", "half"], ["value"]),
        helper.make_node("Slice", ["valid", "starts", "ends", "axes"], ["valid_head"]),  # [批, 10]：手牌 10 行
        helper.make_node("Add", ["valid_head", "one"], ["keep"]),
        helper.make_node("Equal", ["card", "never"], ["never_flags"]),
        helper.make_node("Cast", ["never_flags"], ["never_ints"], to=TensorProto.INT64),
        helper.make_node("ReduceSum", ["never_ints", "axis1"], ["unseen"], keepdims=0),
    ]
    graph = helper.make_graph(nodes, "tiny_policy", inputs, outputs, initialisers)
    model = helper.make_model(graph, opset_imports=[helper.make_opsetid("", 18)], producer_name="solostone")
    model.ir_version = 9
    onnx.checker.check_model(model)
    return model


def main(argv: list[str]) -> int:
    default = pathlib.Path(__file__).resolve().parents[3] / "tests" / "league-tools" / "data" / "tiny-policy.onnx"
    out = pathlib.Path(argv[1]) if len(argv) > 1 else default
    out.parent.mkdir(parents=True, exist_ok=True)
    onnx.save(build(), out)
    print(f"wrote {out} ({out.stat().st_size} bytes)")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
