"""固定起点和样本集合的单卡拟合基准。每个重复从同一检查点重启，不保存实验权重。"""
import hashlib
import json
import math
import statistics
import time
from pathlib import Path

from . import vc_runtime  # noqa: F401

import numpy as np
import torch

from ..gpu_metrics import GpuMonitor
from . import batches as B, corpus
from .checkpoints import load_model, read_checkpoint
from .heads import ALL_WEIGHTS, PLAN


def register(commands):
    check = commands.add_parser("gpu-preflight", help="check benchmark dependencies and visible CUDA devices")
    check.add_argument("--cpu-smoke", action="store_true")
    check.set_defaults(work=preflight)
    cmd = commands.add_parser("gpu-fit", help="benchmark plan training on a strict lock, without publishing weights")
    cmd.add_argument("--corpus", type=Path, required=True)
    cmd.add_argument("--model", type=Path, required=True, help="plan checkpoint prefix or .pt")
    cmd.add_argument("--out", type=Path, required=True)
    cmd.add_argument("--decisions", type=int, help="number of training decisions per run (default 8192)")
    cmd.add_argument("--repeats", type=int, default=3)
    cmd.add_argument("--seed", type=int, default=9731201)
    cmd.add_argument("--cpu-smoke", action="store_true")
    cmd.set_defaults(work=run)


def preflight(args):
    import onnxruntime as ort
    provider = "CPUExecutionProvider" if args.cpu_smoke else "CUDAExecutionProvider"
    if not args.cpu_smoke:
        if not torch.cuda.is_available() or torch.cuda.device_count() != 1:
            raise RuntimeError("one CUDA device required, refusing CPU fallback")
        if torch.cuda.get_device_capability(0)[0] < 8:
            raise RuntimeError("TF32 experiment requires compute capability >= 8.0")
        torch.zeros(1, device="cuda:0")
    if provider not in ort.get_available_providers():
        raise RuntimeError(f"{provider} unavailable")
    with GpuMonitor(enabled=not args.cpu_smoke) as telemetry:
        print("torch", torch.__version__, "CUDA", torch.version.cuda, "ORT", ort.__version__, provider)
    print(json.dumps(telemetry.result()))
    return 0


def matrix(smoke):
    if smoke:
        return [(8, False, False, False), (16, True, False, False)]
    # 先隔离 batch，再以 256 FP32 为参照，每次只切一个开关。
    return [(n, False, True, False) for n in (128, 256, 512)] + [
        (256, True, True, False), (256, False, False, False), (256, False, True, True)]


def _sync(device):
    if device.type == "cuda":
        torch.cuda.synchronize(device)


def _tick(device):
    if device.type == "cpu":
        return time.perf_counter()
    event = torch.cuda.Event(enable_timing=True)
    event.record()
    return event


def _check_gradients(stats):
    if not np.isfinite(stats).all():
        raise ValueError("non-finite loss or gradient")
    if (stats[:, 2:].max(axis=0) <= 0).any():
        raise ValueError("at least one plan head received no gradient, check supervised coverage")


def _measure(path, s, kinds, target, order, held, cfg, device, seed):
    batch, bucket, prefetch, tf32 = cfg
    torch.manual_seed(seed)
    torch.set_float32_matmul_precision("high" if tf32 else "highest")
    torch.backends.cudnn.allow_tf32 = tf32
    model = load_model(path, device, card_ids=s.vocab, arch_names=s.arch_names).train()
    if set(model.heads) != set(PLAN) or model.value_bins <= 1:
        raise ValueError("gpu-fit requires a distributional plan model")
    if any(p.device != device for p in model.parameters()):
        raise RuntimeError("model was not placed on the requested device")
    model.loss_mode = True
    modules = [model.value, model.pointer, model.belief, model.horizon]
    decay, free = model.decay_parameters()
    optimizer = torch.optim.AdamW([{"params": decay, "weight_decay": .01},
                                   {"params": free, "weight_decay": 0.}], lr=3e-4)
    schedule = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, math.ceil(len(order) / batch))
    gpu = device.type == "cuda"
    stats, indices = [], []
    with GpuMonitor(enabled=gpu) as monitor:
        _sync(device)
        if gpu:
            torch.cuda.reset_peak_memory_stats(device)
        start = time.perf_counter()
        ticks = [_tick(device)]
        source = B.iterate(s, kinds, order, batch, device, target, bucket=bucket, seed=[seed, 1])
        for part in B.prefetch(source, device, B.PREFETCH_DEPTH if prefetch else 0):
            indices.append(part.idx)
            optimizer.zero_grad(set_to_none=True)
            loss, _ = B.loss_of(model, part, ALL_WEIGHTS, numbers=False)
            loss.backward()
            norms = [torch.stack([p.grad.detach().norm() for p in mod.parameters() if p.grad is not None]).norm()
                     for mod in modules]
            total = torch.nn.utils.clip_grad_norm_(model.parameters(), 1.)
            stats.append(torch.stack([loss.detach(), total, *norms]))
            optimizer.step()
            schedule.step()
            ticks.append(_tick(device))
        _sync(device)
        seconds = time.perf_counter() - start
        peak = torch.cuda.max_memory_allocated(device) if gpu else None
    if not np.array_equal(np.sort(np.concatenate(indices)), np.sort(order)):
        raise ValueError("lost or duplicated training decisions")
    data = torch.stack(stats).cpu().numpy()
    _check_gradients(data)
    latency = [a.elapsed_time(b) if gpu else 1000 * (b - a) for a, b in zip(ticks, ticks[1:])]
    # 统一按 FP32 读出留出侧，排除量测本身的精度差异。
    model.loss_mode = False
    torch.set_float32_matmul_precision("highest")
    torch.backends.cudnn.allow_tf32 = False
    scores = B.score(model, s, kinds, held, device, batch=min(128, batch) if not gpu else 128, t=target)
    if not scores["visit_count"] or not all(math.isfinite(scores[k]) for k in ("visit_ce", "brier")):
        raise ValueError("validation needs finite Brier and visit CE on supervised decisions")
    return {"seconds": seconds, "decisions_s": len(order) / seconds, "p95_step_ms": float(np.percentile(latency, 95)),
            "peak_allocated_bytes": peak, "gpu": monitor.result(), "step_ms": latency,
            "step_loss_grad_value_policy_belief_horizon": data.tolist(),
            "validation": {k: scores[k] for k in ("brier", "visit_ce", "visit_count")}}


def run(args):
    smoke = args.cpu_smoke
    if not smoke and not torch.cuda.is_available():
        raise RuntimeError("gpu-fit requires CUDA, refusing CPU fallback")
    device = torch.device("cpu" if smoke else "cuda:0")
    if not smoke and torch.cuda.device_count() != 1:
        raise RuntimeError("gpu-fit requires one visible CUDA device")
    n = args.decisions if args.decisions is not None else (64 if smoke else 8192)
    if n < (32 if smoke else 1536) or args.repeats < 3:
        raise ValueError("need at least three repeats and 1536 decisions (32 in CPU smoke)")
    path = args.model if args.model.suffix == ".pt" else Path(str(args.model) + ".pt")
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    lock = corpus.verify(args.corpus)
    if not lock.strict:
        raise ValueError("gpu-fit requires strict admission")
    saved = read_checkpoint(path)
    lock.check_parent(saved, use="gpu-fit checkpoint")
    if (saved.get("fit") or {}).get("corpus_sha256") != lock.digest:
        raise ValueError("gpu-fit requires the original training lock")
    s = lock.load()
    train, test, *_ = lock.divide(s)
    if len(train) < n:
        raise ValueError(f"only {len(train)} train decisions, requested {n}")
    order = np.random.default_rng(args.seed).permutation(train)[:n]
    held = test[np.linspace(0, len(test) - 1, min(len(test), 64 if smoke else 1024), dtype=np.int64)]
    kinds, target = s.row_kinds(), B.targets(s, horizon=True)
    args.out.mkdir(parents=True, exist_ok=False)
    report = {"format": "solostone-gpu-fit/1", "cpu_smoke": smoke, "device": str(device),
              "torch": str(torch.__version__), "cuda": torch.version.cuda, "model_sha256": digest,
              "corpus_sha256": lock.digest, "seed": args.seed, "train": n, "validation": len(held),
              "warmup_runs": 0 if smoke else 1, "cases": [], "complete": False}
    dest = args.out / "report.json"
    precision, cudnn = torch.get_float32_matmul_precision(), torch.backends.cudnn.allow_tf32
    try:
        for cfg in matrix(smoke):
            case = dict(zip(("batch", "buckets", "prefetch", "tf32"), cfg))
            report["cases"].append(case)
            case["runs"] = []
            for i in range(1 if smoke else args.repeats + 1):
                if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                    raise ValueError("checkpoint changed during benchmark")
                print("gpu-fit", cfg, "run", i, flush=True)
                row = _measure(path, s, kinds, target, order, held, cfg, device, args.seed)
                if i == 0 and not smoke:
                    case["warmup"] = row
                else:
                    case["runs"].append(row)
                dest.write_text(json.dumps(report, allow_nan=False, indent=1), encoding="utf-8")
            case["median_decisions_s"] = statistics.median(x["decisions_s"] for x in case["runs"])
            case["p95_step_ms"] = float(np.percentile([ms for x in case["runs"] for ms in x["step_ms"]], 95))
        if corpus.verify(args.corpus).digest != lock.digest or hashlib.sha256(path.read_bytes()).hexdigest() != digest:
            raise ValueError("benchmark inputs changed")
        report["complete"] = True
    except Exception as exc:
        report["error"] = str(exc)
        raise
    finally:
        torch.set_float32_matmul_precision(precision)
        torch.backends.cudnn.allow_tf32 = cudnn
        dest.write_text(json.dumps(report, allow_nan=False, indent=1), encoding="utf-8")
    print(f"gpu-fit report: {dest}")
    return 0
