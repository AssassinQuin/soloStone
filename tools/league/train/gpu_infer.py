"""用固定的验证决定测 ONNX 批推理。计时含主机往返，不含样本编码、排队和对拍。"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
from time import perf_counter_ns

from . import vc_runtime  # noqa: F401
import numpy as np
import torch

from ..gpu_metrics import GpuMonitor
from . import batches, corpus
from .checkpoints import load_model, read_checkpoint

CUDA = "CUDAExecutionProvider"
CPU = "CPUExecutionProvider"


def _sizes(value):
    try:
        sizes = [int(s) for s in value.split(",")]
    except ValueError as error:
        raise argparse.ArgumentTypeError("expected comma-separated integers") from error
    if min(sizes) < 1 or len(set(sizes)) != len(sizes):
        raise argparse.ArgumentTypeError("expected distinct positive batch sizes")
    return sizes


def register(commands):
    """注册独立于搜索和训练的批推理实验。"""
    cmd = commands.add_parser("gpu-infer", help="benchmark ONNX CUDA on strict validation decisions")
    cmd.add_argument("--model", required=True, type=Path, help="prefix of .pt and .onnx")
    cmd.add_argument("--corpus", required=True, type=Path)
    cmd.add_argument("--out", required=True, type=Path)
    cmd.add_argument("--batches", type=_sizes, default="1,8,32,64,128,256")
    cmd.add_argument("--limit", type=int, default=1024)
    cmd.add_argument("--warmup", type=int, default=2)
    cmd.add_argument("--repeats", type=int, default=3)
    cmd.add_argument("--tol", type=float, default=1e-4)
    cmd.add_argument("--cpu-smoke", action="store_true", help="CPU only, no GPU performance claim")
    cmd.set_defaults(work=run)


def _inputs(args, session, model, checkpoint):
    locked = corpus.verify(args.corpus)
    if not locked.strict:
        raise ValueError("gpu-infer requires strict admission")
    locked.check_parent(checkpoint, use="gpu-infer checkpoint")
    samples = locked.load()
    _, validation, *_ = locked.divide(samples)
    meta = session.get_modelmeta().custom_metadata_map
    for key, field, vocab in (("card_vocab", "card_ids", samples.vocab),
                              ("arch_vocab", "arch_names", samples.arch_names)):
        if meta.get(key) != "\n".join(vocab) or checkpoint[field] != list(vocab):
            raise ValueError(f"{key} mismatch between corpus, ONNX and checkpoint")
    names = list(model.output_names)
    if ("logits" not in names or "unseen" not in names or names != [o.name for o in session.get_outputs()]
            or meta.get("outputs") != "\n".join(names)):
        raise ValueError("expected matching ONNX/checkpoint heads including logits and unseen")

    n = min(len(validation), args.limit)
    if not n:
        raise ValueError("no admitted validation decisions")
    idx = validation[np.linspace(0, len(validation) - 1, n, dtype=np.int64)]
    # 只编码一次。所有档位按同一顺序切片，尾批保留原长。
    arrays = next(batches.iterate(samples, samples.row_kinds(), idx, n, "cpu", trim=False)).tensors
    feeds = {name: tensor.numpy() for name, tensor in arrays.items()}
    if not all(np.isfinite(v).all() for v in feeds.values()):
        raise ValueError("non-finite validation input")
    reference = {name: [] for name in names}
    for start in range(0, n, 64):
        outputs = model(**{key: v[start:start + 64] for key, v in arrays.items()})
        for name, out in zip(names, outputs, strict=True):
            reference[name].append(out.numpy())
    return (feeds, {k: np.concatenate(v) for k, v in reference.items()},
            dict(corpus_sha256=locked.digest, validation=len(validation), indices=idx.tolist()))


def _shape_node(op, details):
    # CUDA EP 会把动态形状计算留给 CPU。只接受明确的形状查询及纯整数辅助运算。
    if op in {"Shape", "Size"}:
        return True
    if op not in {"Gather", "Unsqueeze", "Squeeze", "Concat", "Slice", "Cast", "Add", "Sub", "Mul",
                  "Div", "Reshape", "Transpose", "Equal", "Where", "Range", "ReduceProd"}:
        return False
    inputs, outputs = details.get("input_type_shape"), details.get("output_type_shape")
    return bool(inputs and outputs and all(t and set(t) <= {"int32", "int64", "bool"} for t in inputs + outputs))


def _nodes(events, expected):
    counts = {CPU: Counter(), CUDA: Counter()}
    for event in events:
        if event.get("cat") != "Node":
            continue
        info = event.get("args", {})
        provider, op = info.get("provider"), info.get("op_name")
        if not provider and event.get("name", "").endswith(("_fence_before", "_fence_after")):
            continue  # fence 事件没有执行节点
        if not op or provider not in counts:
            raise ValueError("missing or unknown node provider")
        if provider != expected and not (provider == CPU and _shape_node(op, info)):
            raise ValueError(f"unexpected computation on {provider}: {op}")
        counts[provider][op] += 1
    if not any("MatMul" in op or "Gemm" in op or "Attention" in op for op in counts[expected]):
        raise ValueError(f"no matrix kernel evidence for {expected}")
    return counts


def _compare(reference, outputs, legal):
    gaps = {}
    for key, actual in outputs.items():
        expected = reference[key]
        if actual.shape != expected.shape or actual.shape[0] != len(legal) or not actual.size:
            raise ValueError(f"{key}: shape mismatch")
        if not (np.isfinite(actual).all() and np.isfinite(expected).all()):
            raise ValueError(f"{key}: non-finite output")
        gaps[key] = float(np.abs(expected.astype(np.float64) - actual).max())
    # 单选和换牌没有策略选择。搜索访问目标也参与，两边都只在合法动作中取最大值。
    choose = legal.sum(axis=1) > 1
    def picks(values):
        return np.argmax(np.where(legal, values["logits"], -np.inf), axis=1)
    changed = int(((picks(reference) != picks(outputs)) & choose).sum())
    return gaps, changed, int(choose.sum())


def _measure(session, feeds, reference, size, args):
    n = len(feeds["card"])
    names = list(reference)
    parts = [{k: v[i:i + size] for k, v in feeds.items()} for i in range(0, n, size)]
    elapsed, rates, changes = [], [], []
    worst = dict.fromkeys(names, 0.)
    seen = int((reference["unseen"] == 0).sum())
    with GpuMonitor(enabled=not args.cpu_smoke) as monitor:
        for _ in range(args.warmup):
            session.run(names, parts[0])
        for _ in range(args.repeats):
            durations, values = [], []
            for part in parts:
                start = perf_counter_ns()
                result = session.run(names, part)
                durations.append(perf_counter_ns() - start)
                values.append(result)
            elapsed.append(durations)
            rates.append(n * 1e9 / sum(durations))
            outputs = dict(zip(names, map(np.concatenate, zip(*values, strict=True)), strict=True))
            gaps, changed, choices = _compare(reference, outputs, feeds["is_action"] > 0)
            changes.append(changed)
            for name, gap in gaps.items():
                worst[name] = max(worst[name], gap)
    return dict(batch=size, actual_max_batch=min(n, size), decisions=n, calls=len(parts),
                fill_ratio=n / (size * len(parts)), call_ns=elapsed, median_ms=float(np.median(elapsed) / 1e6),
                p95_ms=float(np.percentile(elapsed, 95) / 1e6), decisions_per_second=rates,
                median_decisions_per_second=float(np.median(rates)), seen_decisions=seen,
                seen_decisions_per_second=float(np.median(rates)) * seen / n,
                max_abs_error=worst, action_choices=choices, disagreements=changes,
                max_disagreement_rate=max(changes) / choices if choices else None, gpu=monitor.result(),
                passed=worst["unseen"] == 0 and max(worst.values()) < args.tol and max(changes) == 0)


@torch.inference_mode()
def run(args):
    """测量一次完整的批量扫描，保留逐次调用耗时和节点执行证据。"""
    import onnxruntime as ort

    if args.repeats < 3 or min(args.warmup, args.limit) < 1 or not np.isfinite(args.tol) or args.tol <= 0:
        raise ValueError("require repeats >= 3 and positive warmup, limit and finite tolerance")
    provider = CPU if args.cpu_smoke else CUDA
    if provider not in ort.get_available_providers():
        raise ValueError(f"{provider} unavailable")
    pt, graph = args.model.with_suffix(".pt"), args.model.with_suffix(".onnx")
    args.out.mkdir(parents=True, exist_ok=False)
    options = ort.SessionOptions()
    options.enable_profiling = True
    options.profile_file_prefix = str(args.out / "nodes")
    providers = [CPU] if args.cpu_smoke else [(CUDA, {"device_id": 0, "use_tf32": 0})]
    session = ort.InferenceSession(str(graph), sess_options=options, providers=providers)
    session.disable_fallback()
    if session.get_providers()[:1] != [provider]:
        raise ValueError(f"{provider} not active")
    checkpoint = read_checkpoint(pt)
    model = load_model(pt, torch.device("cpu")).float().eval()
    torch.set_float32_matmul_precision("highest")
    feeds, reference, data = _inputs(args, session, model, checkpoint)
    # 同一会话只追踪一次完整前向。计时前关闭追踪，避免逐节点打点影响小批次。
    session.run(list(reference), {k: v[:1] for k, v in feeds.items()})
    profile = Path(session.end_profiling())
    nodes = _nodes(json.loads(profile.read_text(encoding="utf-8")), provider)
    report = dict(mode="cpu-smoke" if args.cpu_smoke else "cuda", torch=str(torch.__version__),
                  onnxruntime=ort.__version__, providers=session.get_providers(), profile=profile.name,
                  provider_options=session.get_provider_options().get(provider), nodes=nodes,
                  sha256={p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in (pt, graph)},
                  data=data, warmup=args.warmup, repeats=args.repeats, tol=args.tol, results=[])
    for size in args.batches:
        result = _measure(session, feeds, reference, size, args)
        report["results"].append(result)
        print(f"{provider} batch={size} actual={result['actual_max_batch']} "
              f"decisions/s={result['median_decisions_per_second']:.2f} P95={result['p95_ms']:.3f}ms "
              f"passed={result['passed']}", flush=True)
    report["passed"] = all(row["passed"] for row in report["results"])
    (args.out / "report.json").write_text(json.dumps(report, allow_nan=False, indent=2) + "\n", encoding="utf-8")
    return 0 if report["passed"] else 1
