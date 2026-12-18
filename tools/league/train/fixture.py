"""生成 proof 用的最小 ONNX 模型：tests/league-tools/data/tiny-evaluator.onnx（V2 路径第 7 步起的 fixture；
旧的 tiny-policy.onnx 不动，第 9 步之前的 proof 还读它）。

它的输入和训练器导出的模型一样（13 个输入，名字和形状见 sim/league/Evaluator.cs 和 tools/league/train/model.py 的
文档字符串）；输出是头集里的头的输出（--heads，默认 v2：8 个输出，和 tiny-policy.onnx 一样），里面没有网络
（opset 18，ir_version=9）。元数据带 card_vocab、arch_vocab、deck_profile_len（评估器建会话时核对的那三条），
另带 route_classes（route 的宽度）、head_set、outputs（换行连接的输出名）——训练器导出的模型也有这几条。
每个输出由什么决定（proof 引这一段）：
  logits   a_num 第 0 格（动作种类码）× is_action：每个动作位置的分数就是那个动作行的第 0 个数
           （所以它总挑第 0 个数最大的那个动作），不是动作的位置是 −1e9（掩码，同真实网络和训练器导出的约定）。
           只有动作段 [批, 512]，不拼状态段；C# 只读前 ActionCount 个。
  value    num 前 171 行、每行前 4 个数（num[:, :171, 0:4]）全体求均值（行和列一起平均，得 [批]），
           × 0.05 过 Sigmoid——由状态行决定、与动作无关。
  win_now  同一个均值 × 0.03 过 Sigmoid；lose_soon × 0.02。三个输出数值不同，但都只由状态行决定。
  keep     valid 第 18 到 27 行（手牌 10 行的有效位）+ 1：每一行都留。
  belief   deck_valid 第 1 到 8 份（第 0 份是我的牌表）÷ max(它们的和, 1)：合法候选行上均匀、和为 1，
           不是候选的行是 0；一份候选都没有（deck_valid[:, 1:] 全 0）时输出全 0——分母被 max 兜底成 1，
           不除零（真实网络这时也是全 0：softmax 给出 1/8 均匀，再乘上全 0 的掩码）。
  route    num 前 171 行、每行前 4 个数按行求均值（4 个数各得一个均值，得 [批, 4]），乘一个固定的
           [4, 类数] 常数权重（MatMul）；类数是 ROUTE_CLASSES（训练器 model.ROUTE_CLASSES 的同一个数）。
  unseen   card 等于 -2 的行数（永远是 0）。
头集里没有的头不出那个输出；这时动作张量 a_num、is_action 没有别的输出用，为了让输入表照旧是 13 个
（C# 的评估器按名字喂 13 个），给状态的输出加一个恒为 0 的、由它们算出来的数——训练器导出时也是这么做的。

league-evaluator / league-neural-policy / league-search 用它钉住模拟器这一边的接线：输入怎么摆、输出怎么读、
只在动作段里挑、换牌怎么合成一个决定、不硬答的时候退回合法清单第一项。

用法：python tools/league/train/fixture.py [输出文件] [--heads value|v1|v2] [--card-vocab <每行一个卡牌 ID 的文件>]
        [--arch-vocab <每行一个原型名的文件>]。
要用装了 onnx 的环境（训练用的虚拟环境里就有）。deck_profile_len=52、route_classes、head_set、outputs 总是写进
metadata_props；两个词表文件给了才写 card_vocab / arch_vocab。评估器建会话时核对词表，所以词表必须从引擎导：
先 sim --dump-vocab <前缀>（写 <前缀>-cards.txt 和 <前缀>-archs.txt），再把这两个文件传进来。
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
CANDIDATE_SLOT_START = 1  # deck_valid 的候选份从第 1 份起（第 0 份是我的牌表），共 8 份
MAX_CANDIDATES = 8        # Observation.MaxCandidates
ROUTE_CLASSES = 4         # tools/league/train/model.py 的 ROUTE_CLASSES（路线头的类数）
HEAD_SLOTS = 4     # value / win_now / lose_soon / route 读每行前 4 个数
VALUE_COEF = 0.05
WIN_NOW_COEF = 0.03
LOSE_SOON_COEF = 0.02
HEAD_SETS = {"value": ("value",), "v1": ("value", "policy", "keep"), "v2": ("value", "policy", "keep", "win_now", "lose_soon", "route", "belief")}


def build(heads="v2") -> onnx.ModelProto:
    heads = HEAD_SETS[heads] if isinstance(heads, str) else tuple(heads)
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
    outputs = []
    if "policy" in heads:
        outputs.append(helper.make_tensor_value_info("logits", TensorProto.FLOAT, [batch, ACTION_ROWS]))
    state_outputs = [name for name in ("value", "win_now", "lose_soon") if name in heads]
    outputs += [helper.make_tensor_value_info(name, TensorProto.FLOAT, [batch]) for name in state_outputs]
    if "keep" in heads:
        outputs.append(helper.make_tensor_value_info("keep", TensorProto.FLOAT, [batch, HAND_ROWS]))
    if "belief" in heads:
        outputs.append(helper.make_tensor_value_info("belief", TensorProto.FLOAT, [batch, MAX_CANDIDATES]))
    if "route" in heads:
        outputs.append(helper.make_tensor_value_info("route", TensorProto.FLOAT, [batch, ROUTE_CLASSES]))
    outputs.append(helper.make_tensor_value_info("unseen", TensorProto.INT64, [batch]))

    def constant(name: str, dtype, value) -> onnx.TensorProto:
        return numpy_helper.from_array(np.array(value, dtype=dtype), name)

    # 状态输出的次序照训练器的 OUTPUTS：value、win_now、lose_soon；route 的系数各是一个标量。
    coefs = [constant("value_coef", np.float32, VALUE_COEF), constant("win_now_coef", np.float32, WIN_NOW_COEF),
             constant("lose_soon_coef", np.float32, LOSE_SOON_COEF)]
    initialisers = [
        constant("slot0", np.int64, 0), constant("never", np.int64, -2), constant("one", np.float32, 1.0),
        constant("mask_scale", np.float32, 1e9), constant("zero", np.float32, 0.0),
        *coefs,
        constant("head_starts", np.int64, [0, 0]), constant("head_ends", np.int64, [STATE_ROWS, HEAD_SLOTS]),
        constant("head_axes", np.int64, [1, 2]), constant("mean_axes", np.int64, [1, 2]),
        constant("route_axes", np.int64, [1]),
        constant("hand_starts", np.int64, [HAND_OFFSET]), constant("hand_ends", np.int64, [HAND_OFFSET + HAND_ROWS]),
        constant("cand_starts", np.int64, [CANDIDATE_SLOT_START]),
        constant("cand_ends", np.int64, [CANDIDATE_SLOT_START + MAX_CANDIDATES]),
        constant("axis1", np.int64, [1]),
        constant("route_weights", np.float32, np.arange(HEAD_SLOTS * ROUTE_CLASSES, dtype=np.float32)
                 .reshape(HEAD_SLOTS, ROUTE_CLASSES) * 0.01),
    ]
    nodes = []
    if "policy" in heads:
        # logits：is_action ? 动作行的第 0 格（动作种类码） : −1e9——即 code × is_action + (is_action − 1) × 1e9，
        # 与真实网络和训练器导出（model.py 的 forward、test_train.py 的 Export）同一约定：掩过的位置 softmax 前已压没。
        nodes += [
            helper.make_node("Gather", ["a_num", "slot0"], ["action_code"], axis=2),          # [批, 动作行]：动作行的第 0 格
            helper.make_node("Mul", ["action_code", "is_action"], ["scored"]),                # 动作位置：分数 = 种类码
            helper.make_node("Sub", ["is_action", "one"], ["mask"]),                          # 不是动作的位置：−1
            helper.make_node("Mul", ["mask", "mask_scale"], ["masked"]),                      # × 1e9 → −1e9
            helper.make_node("Add", ["scored", "masked"], ["logits"]),                        # 动作位置加的是 0
        ]
    if state_outputs or "route" in heads:
        # 状态头：num 前 171 行、每行前 4 个数。
        nodes.append(helper.make_node("Slice", ["num", "head_starts", "head_ends", "head_axes"], ["state_head"]))  # [批, 171, 4]
    # 没有策略头时 a_num、is_action 没有输出用：让状态的输出形式上依赖它们（加恒为 0 的数），输入表照旧 13 个。
    tie = "tie" if "policy" not in heads and state_outputs else "zero"
    if tie == "tie":
        nodes += [
            helper.make_node("ReduceSum", ["is_action"], ["actions_sum"], keepdims=0),                # 标量
            helper.make_node("ReduceSum", ["a_num"], ["action_numbers_sum"], keepdims=0),             # 标量
            helper.make_node("Add", ["actions_sum", "action_numbers_sum"], ["tie_sum"]),
            helper.make_node("Mul", ["tie_sum", "zero"], ["tie"]),
        ]
    if state_outputs:
        # value / win_now / lose_soon：全体求均值（行和列一起，得 [批]），三个系数各过一次 Sigmoid（价值不读动作）。
        nodes.append(helper.make_node("ReduceMean", ["state_head", "mean_axes"], ["state_mean"], keepdims=0))  # [批]
        for name, coef in zip(state_outputs, ("value_coef", "win_now_coef", "lose_soon_coef")):
            nodes.append(helper.make_node("Mul", ["state_mean", coef], [name + "_raw"]))
            nodes.append(helper.make_node("Sigmoid", [name + "_raw"], [name + "_prob"]))
            nodes.append(helper.make_node("Add", [name + "_prob", tie], [name]))       # 加的是 0
    if "keep" in heads:
        # keep：手牌 10 行的有效位 + 1（全留）。
        nodes += [
            helper.make_node("Slice", ["valid", "hand_starts", "hand_ends", "axis1"], ["valid_hand"]),    # [批, 10]
            helper.make_node("Add", ["valid_hand", "one"], ["keep"]),
        ]
    if "belief" in heads:
        # belief：deck_valid 第 1 到 8 份（候选）÷ max(和, 1)——合法行上均匀、和为 1；全 0 时输出全 0（分母兜底成 1，不除零）。
        nodes += [
            helper.make_node("Slice", ["deck_valid", "cand_starts", "cand_ends", "axis1"], ["belief_cand"]),  # [批, 8]
            helper.make_node("ReduceSum", ["belief_cand", "axis1"], ["belief_sum"], keepdims=1),              # [批, 1]
            helper.make_node("Max", ["belief_sum", "one"], ["belief_denom"]),
            helper.make_node("Div", ["belief_cand", "belief_denom"], ["belief"]),
        ]
    if "route" in heads:
        # route：按行求均值（4 个数各得一个均值，得 [批, 4]）× 固定的 [4, 类数] 常数权重。
        nodes += [
            helper.make_node("ReduceMean", ["state_head", "route_axes"], ["route_mean"], keepdims=0),         # [批, 4]
            helper.make_node("MatMul", ["route_mean", "route_weights"], ["route"]),                           # [批, 类数]
        ]
    # unseen：card 等于 -2 的行数（永远是 0）。
    nodes += [
        helper.make_node("Equal", ["card", "never"], ["never_flags"]),
        helper.make_node("Cast", ["never_flags"], ["never_ints"], to=TensorProto.INT64),
        helper.make_node("ReduceSum", ["never_ints", "axis1"], ["unseen"], keepdims=0),
    ]
    used = {name for node in nodes for name in node.input}
    graph = helper.make_graph(nodes, "tiny_evaluator", inputs, outputs, [item for item in initialisers if item.name in used])
    model = helper.make_model(graph, opset_imports=[helper.make_opsetid("", 18)], producer_name="solostone")
    model.ir_version = 9
    onnx.checker.check_model(model)
    return model


def main(argv: list[str]) -> int:
    default = pathlib.Path(__file__).resolve().parents[3] / "tests" / "league-tools" / "data" / "tiny-evaluator.onnx"
    out = pathlib.Path(default)
    heads, vocab_files = "v2", {}
    rest = list(argv[1:])
    if rest and not rest[0].startswith("--"):
        out = pathlib.Path(rest.pop(0))
    while rest:
        flag = rest.pop(0)
        if flag in ("--card-vocab", "--arch-vocab"):
            vocab_files[flag[2:].replace("-", "_")] = pathlib.Path(rest.pop(0))
        elif flag == "--heads":
            heads = rest.pop(0)
            if heads not in HEAD_SETS:
                raise SystemExit(f"unknown head set {heads}: one of {', '.join(HEAD_SETS)}")
        else:
            raise SystemExit(f"unknown option {flag}")
    model = build(heads)

    def put(key: str, value: str) -> None:
        prop = model.metadata_props.add()
        prop.key, prop.value = key, value

    put("deck_profile_len", str(PROFILE_LEN))
    put("route_classes", str(ROUTE_CLASSES))
    put("head_set", heads)
    put("outputs", "\n".join(output.name for output in model.graph.output))
    for key, path in vocab_files.items():
        ids = [line.strip() for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]
        put(key, "\n".join(ids))
    out.parent.mkdir(parents=True, exist_ok=True)
    onnx.save(model, out)
    print(f"wrote {out} ({out.stat().st_size} bytes; heads {HEAD_SETS[heads]}; outputs {[output.name for output in model.graph.output]})")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
