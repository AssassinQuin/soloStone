"""生成 proof 用的最小 ONNX 模型（tests/league-tools/data/tiny-policy.onnx）。

它的输入输出和训练器导出的模型一样（名字、形状见 sim/league/NeuralPolicy.cs），里面没有网络：
每个动作位置的分数就是那个动作行的第 0 个数（所以它总挑第 0 个数最大的那个动作），报的胜率恒为 0.5，
换牌时手牌每一行都留，「没见过的卡」数的是 card 等于 -2 的行（永远是 0）。状态行位置的分数没有意义：
C# 只在动作位置（171 之后）读。league-neural-policy 用它钉住模拟器这一边的接线：输入怎么摆、输出怎么读、
只在动作位置里挑、换牌怎么合成一个决定、不硬答的时候退回贪心。

用法：python tools/league/train/fixture.py [输出文件] [--card-vocab <每行一个卡牌 ID 的文件>] [--arch-vocab <每行一个原型名的文件>]。
要用装了 onnx 的环境（训练用的虚拟环境里就有）。deck_profile_len=52 总是写进 metadata_props；
两个词表文件给了才写 card_vocab / arch_vocab。2b 步的约定是 NeuralPolicy 建会话时核对词表：
proof 的模型要是也得带词表，主代理重生成时从 CardIndex 导一份（每行一个 ID）传进来。
"""
from __future__ import annotations

import pathlib
import sys

import numpy as np
import onnx
from onnx import TensorProto, helper, numpy_helper

STATE_ROWS = 171   # Observation.MaxRows
ACTION_ROWS = 512  # Observation.MaxActions
WIDTH = 16         # Observation.Width
PROFILES = 9       # deck_num 的份数：0 我的牌表，1–8 候选
PROFILE_LEN = 52   # Observation.ProfileLen
HAND_ROWS = 10     # Observation.MaxHand
HAND_OFFSET = 18   # Observation.FixedRows：手牌行从第 18 行起
LOGIT_ROWS = STATE_ROWS + ACTION_ROWS


def build() -> onnx.ModelProto:
    batch = "batch"
    inputs = [
        helper.make_tensor_value_info("card", TensorProto.INT64, [batch, STATE_ROWS]),
        helper.make_tensor_value_info("card2", TensorProto.INT64, [batch, STATE_ROWS]),
        helper.make_tensor_value_info("deck", TensorProto.INT64, [batch, STATE_ROWS]),
        helper.make_tensor_value_info("num", TensorProto.FLOAT, [batch, STATE_ROWS, WIDTH]),
        helper.make_tensor_value_info("kind", TensorProto.INT64, [batch, STATE_ROWS]),
        helper.make_tensor_value_info("valid", TensorProto.FLOAT, [batch, STATE_ROWS]),
        helper.make_tensor_value_info("a_card", TensorProto.INT64, [batch, ACTION_ROWS]),
        helper.make_tensor_value_info("a_card2", TensorProto.INT64, [batch, ACTION_ROWS]),
        helper.make_tensor_value_info("a_num", TensorProto.FLOAT, [batch, ACTION_ROWS, WIDTH]),
        helper.make_tensor_value_info("a_valid", TensorProto.FLOAT, [batch, ACTION_ROWS]),
        helper.make_tensor_value_info("is_action", TensorProto.FLOAT, [batch, ACTION_ROWS]),
        helper.make_tensor_value_info("deck_num", TensorProto.FLOAT, [batch, PROFILES, PROFILE_LEN]),
        helper.make_tensor_value_info("deck_valid", TensorProto.FLOAT, [batch, PROFILES]),
    ]
    outputs = [
        helper.make_tensor_value_info("logits", TensorProto.FLOAT, [batch, LOGIT_ROWS]),
        helper.make_tensor_value_info("value", TensorProto.FLOAT, [batch]),
        helper.make_tensor_value_info("keep", TensorProto.FLOAT, [batch, HAND_ROWS]),
        helper.make_tensor_value_info("unseen", TensorProto.INT64, [batch]),
    ]

    def constant(name: str, dtype, value) -> onnx.TensorProto:
        return numpy_helper.from_array(np.array(value, dtype=dtype), name)

    initialisers = [
        constant("slot0", np.int64, 0), constant("row0", np.int64, 0), constant("zero", np.float32, 0.0),
        constant("half", np.float32, 0.5), constant("one", np.float32, 1.0), constant("never", np.int64, -2),
        constant("hand_starts", np.int64, [HAND_OFFSET]), constant("hand_ends", np.int64, [HAND_OFFSET + HAND_ROWS]),
        constant("axes", np.int64, [1]), constant("axis1", np.int64, [1]),
    ]
    nodes = [
        helper.make_node("Gather", ["num", "slot0"], ["state_code"], axis=2),            # [批, 状态行]：每行第 0 格
        helper.make_node("Gather", ["a_num", "slot0"], ["action_code"], axis=2),         # [批, 动作行]：动作行的第 0 格（动作种类）
        helper.make_node("Mul", ["action_code", "is_action"], ["action_logits"]),        # 不是动作的位置是 0
        helper.make_node("Concat", ["state_code", "action_logits"], ["logits"], axis=1),  # [批, 683]；C# 只读动作位置
        helper.make_node("Gather", ["logits", "row0"], ["row_value"], axis=1),           # [批]
        helper.make_node("Mul", ["row_value", "zero"], ["zeroed"]),
        helper.make_node("Add", ["zeroed", "half"], ["value"]),
        helper.make_node("Slice", ["valid", "hand_starts", "hand_ends", "axes"], ["valid_hand"]),  # [批, 10]：手牌 10 行
        helper.make_node("Add", ["valid_hand", "one"], ["keep"]),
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
    out = pathlib.Path(default)
    vocab_files = {}
    rest = list(argv[1:])
    if rest and not rest[0].startswith("--"):
        out = pathlib.Path(rest.pop(0))
    while rest:
        flag = rest.pop(0)
        if flag in ("--card-vocab", "--arch-vocab"):
            vocab_files[flag[2:].replace("-", "_")] = pathlib.Path(rest.pop(0))
        else:
            raise SystemExit(f"unknown option {flag}")
    model = build()

    def put(key: str, value: str) -> None:
        prop = model.metadata_props.add()
        prop.key, prop.value = key, value

    put("deck_profile_len", str(PROFILE_LEN))
    for key, path in vocab_files.items():
        ids = [line.strip() for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]
        put(key, "\n".join(ids))
    out.parent.mkdir(parents=True, exist_ok=True)
    onnx.save(model, out)
    print(f"wrote {out} ({out.stat().st_size} bytes)")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
