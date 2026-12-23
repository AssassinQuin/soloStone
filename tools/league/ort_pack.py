"""ONNX 模型的 fp16 旁挂转换：fp16 <aligned.onnx> <out> 把 fp32 导出转成保守 mixed fp16，写出调用方命名的
旁挂文件（如 aligned-20261222.fp16.onnx），绝不覆盖输入。策略是保守 mixed：只有 MatMul、Gemm、Conv 三个算子
在 fp16 里计算——独占它们的权重原位转 fp16，激活用 Cast 进出；其余节点、图的输入和输出一律保留 fp32，
Softmax/Reduce/LayerNorm 这类精度敏感的算子因此天然不动，C# 评估器照旧喂 float、读 float。
实现只用 onnx + numpy（onnxconverter_common 是整图转 fp16，跟这份保守策略不同，也不给 requirements 加新依赖）。
跑在训练 venv（/cache/venv-train-linux/bin/python，onnx 和 onnxruntime 都在）。"""
import argparse
import itertools
import os
from pathlib import Path

import numpy as np
import onnx
from onnx import TensorProto, helper, numpy_helper

# 在 fp16 里参与计算的算子：矩阵乘类（torch 的 Linear 导出成 Gemm/MatMul，卷积导出成 Conv）。
_MATMUL_OPS = ("MatMul", "Gemm", "Conv")
_FP32 = int(TensorProto.FLOAT)
_FP16 = int(TensorProto.FLOAT16)


def fp16(model_path: str, out_path: str) -> int:
    """fp32 ONNX 转保守 mixed fp16，写 out_path，输入不动，返回 0。输入输出同路径、外部权重文件、
    已带 fp16 权重、带子图或 opset 早于 7 的模型都拒绝转换并说明原因（宁可不做，不做半转的文件）。"""
    src, dst = Path(model_path), Path(out_path)
    if os.path.realpath(src) == os.path.realpath(dst):
        raise SystemExit(f"refusing to write {dst}: it is the input; the fp16 sidecar is a separate file beside the aligned export")
    model = onnx.load(str(src))
    graph = model.graph
    if any(init.data_location == TensorProto.EXTERNAL for init in graph.initializer):
        raise SystemExit("the model keeps its weights in external files; this tool only converts self-contained exports")
    if any(init.data_type == TensorProto.FLOAT16 for init in graph.initializer):
        raise SystemExit("the model already carries fp16 weights; refusing to convert it a second time")
    if any(vi.type.tensor_type.elem_type == TensorProto.FLOAT16 for vi in graph.output):
        raise SystemExit("a graph output is already fp16; this looks like an already-converted file")
    for node in graph.node:
        if any(a.type in (onnx.AttributeProto.GRAPH, onnx.AttributeProto.GRAPHS) for a in node.attribute):
            raise SystemExit(f"{node.op_type} carries a subgraph; the conversion only walks a straight graph")
    opset = next((d.version for d in model.opset_import if d.domain in ("", "ai.onnx")), 0)
    if opset < 7:
        raise SystemExit(f"opset {opset} predates Cast's FLOAT16 target (opset 7); export at a newer opset")

    consumers = {}
    for node in graph.node:
        for name in node.input:
            consumers.setdefault(name, []).append(node)
    out_names = {vi.name for vi in graph.output}
    declared_inputs = {vi.name for vi in graph.input}
    target_ids = {id(node) for node in graph.node if node.op_type in _MATMUL_OPS}

    # 独占矩阵乘的 fp32 权重原位转 fp16；还被别的节点读的权重不动，改在节点入口补 Cast（否则另一个读者拿到 fp16）。
    # 图输入里登记的权重（老式写法）不转：那里的声明还是 fp32，原位改型会让声明和真值对不上。
    exclusive = {}
    for init in graph.initializer:
        uses = consumers.get(init.name, [])
        if uses and init.name not in declared_inputs and init.data_type == TensorProto.FLOAT \
                and all(id(n) in target_ids for n in uses):
            exclusive[init.name] = init

    # 矩阵乘的输出若只被别的矩阵乘读、又不在图输出上，就留在 fp16（省一对来回的 Cast）；其余回 fp32。
    fp16_out = set()
    for node in graph.node:
        if id(node) not in target_ids:
            continue
        for name in node.output:
            uses = consumers.get(name, [])
            if name and name not in out_names and uses and all(id(n) in target_ids for n in uses):
                fp16_out.add(name)

    converted = 0
    for name, init in exclusive.items():
        init.CopyFrom(numpy_helper.from_array(numpy_helper.to_array(init).astype(np.float16), name))
        converted += 1

    counter = itertools.count(1)
    nodes_out = []
    casts = 0
    for node in graph.node:
        if id(node) not in target_ids:
            nodes_out.append(node)
            continue
        for i, name in enumerate(node.input):
            if not name or name in exclusive or name in fp16_out:
                continue          # 空槽、已转 fp16 的权重、上游已是 fp16 的中间量：不用补
            cast = helper.make_node("Cast", [name], [f"{name}_to_fp16_{next(counter)}"], to=_FP16)
            nodes_out.append(cast)
            node.input[i] = cast.output[0]
            casts += 1
        nodes_out.append(node)
        for i, name in enumerate(node.output):
            if not name or name in fp16_out:
                continue
            # 出侧接线：矩阵乘的输出换内部 fp16 名，Cast 产出原名——所有读者（含图输出）拿到的还是 fp32 的原名。
            node.output[i] = f"{name}_fp16_{next(counter)}"
            cast = helper.make_node("Cast", [node.output[i]], [name], to=_FP32)
            nodes_out.append(cast)
            casts += 1
    # torch 导出的节点顺序不保证严格拓扑（checker 不查原文件，ORT 自己解析）；插入 Cast 后再交给 checker 就会
    # 悬空报错——落盘前按「输入已有人产」稳定重排一次，顺带把插入的 Cast 归位。
    nodes_out = _topological(nodes_out, {i.name for i in graph.initializer} | declared_inputs)
    del graph.node[:]
    graph.node.extend(nodes_out)
    for vi in graph.value_info:                  # 留在 fp16 的中间量，声明跟着改型（有声明才有的可改）
        if vi.name in fp16_out:
            vi.type.tensor_type.elem_type = _FP16

    onnx.checker.check_model(model)
    onnx.save(model, str(dst))
    print(f"ort_pack: {dst.name}: {converted} weight tensors to fp16, {casts} cast nodes, "
          f"{len(fp16_out)} matmul-to-matmul links kept fp16; graph inputs/outputs and every non-matmul op stay fp32; "
          f"{src.stat().st_size} -> {dst.stat().st_size} bytes")
    return 0


def _topological(nodes, seeds):
    """Kahn 稳定重排：只依赖「输入已有人产」（与 dtype 无关），保不住依赖关系的空槽（可选输入）跳过。"""
    remaining = list(nodes)
    available = set(seeds)
    out = []
    while remaining:
        rest = []
        progressed = False
        for node in remaining:
            if all(not name or name in available for name in node.input):
                out.append(node)
                available.update(node.output)
                progressed = True
            else:
                rest.append(node)
        if not progressed:
            raise SystemExit("the node list has a dependency cycle after cast insertion; refusing to save")
        remaining = rest
    return out


def main() -> int:
    parser = argparse.ArgumentParser(description="把 fp32 的联赛 ONNX 导出转成保守 mixed fp16 的旁挂文件")
    commands = parser.add_subparsers(dest="command", required=True)
    convert = commands.add_parser("fp16", help="fp32 ONNX 转 mixed fp16 旁挂文件（绝不覆盖输入）")
    convert.add_argument("model", help="对齐导出的 fp32 模型，如 aligned-20261222.onnx")
    convert.add_argument("out", help="要写出的旁挂文件（调用方命名，如 aligned-20261222.fp16.onnx）")
    args = parser.parse_args()
    if args.command == "fp16":
        return fp16(args.model, args.out)
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
