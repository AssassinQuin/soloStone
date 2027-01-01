"""复核同一套基准的模型与清单身份，保留各项指标，不自动选型。"""
import json
from pathlib import Path
from statistics import median


def register(commands):
    cmd = commands.add_parser("gpu-report", help="verify and summarize inference, wave and fit reports")
    cmd.add_argument("--run", type=Path, required=True)
    cmd.add_argument("--out", type=Path)
    cmd.set_defaults(work=run)


def summarize(infer, wave, fit):
    if not (infer["passed"] and wave["complete"] and fit["complete"]):
        raise ValueError("incomplete or failed benchmark")
    mode = "cpu-smoke" if fit["cpu_smoke"] else "cuda"
    if wave["mode"] != mode or infer["mode"] != mode:
        raise ValueError("mixed CPU and GPU results")
    if (infer["sha256"]["model.onnx"] != wave["model_sha256"]
            or infer["sha256"]["model.pt"] != fit["model_sha256"]
            or infer["data"]["corpus_sha256"] != fit["corpus_sha256"]):
        raise ValueError("benchmark model or corpus mismatch")
    rows, groups, cases = infer["results"], wave["waves"], fit["cases"]
    if set(groups) != {"4", "8", "32"} or not rows or not cases:
        raise ValueError("missing benchmark cases")
    if mode == "cuda":
        if ([r["batch"] for r in rows] != [1, 8, 32, 64, 128, 256] or len(cases) != 6
                or min(infer["repeats"], wave["repeats"], *(len(c["runs"]) for c in cases)) < 3):
            raise ValueError("incomplete GPU matrix")
        monitors = [row["gpu"] for row in rows] + [
            r["gpu"] for g in [*groups.values(), *cases] for r in g["runs"]]
        if not all(m["enabled"] for m in monitors) or len({(m["gpu"], m["driver"]) for m in monitors}) != 1:
            raise ValueError("inconsistent GPU telemetry")
    warnings = []
    if any(r["actual_max_batch"] < r["batch"] for r in rows):
        warnings.append("not enough validation decisions to fill every requested batch")
    if any(not r["action_choices"] or not r["seen_decisions"] for r in rows):
        warnings.append("missing choices or fully seen decisions")
    if any(g["summary"]["fallback_rate"] or g["summary"]["refusal_rate"] for g in groups.values()):
        warnings.append("wave includes refused leaves or fallbacks, inspect effective decisions")
    return {"mode": mode, "warnings": warnings, "corpus_sha256": fit["corpus_sha256"], "sha256": infer["sha256"],
            "inference": [{k: r[k] for k in ("batch", "actual_max_batch", "median_decisions_per_second",
                                             "seen_decisions_per_second", "p95_ms", "max_disagreement_rate")} for r in rows],
            "waves": {name: group["summary"] for name, group in groups.items()},
            "fit": [{**{k: c[k] for k in ("batch", "buckets", "prefetch", "tf32", "median_decisions_s", "p95_step_ms")},
                     **{k: median(r["validation"][k] for r in c["runs"]) for k in ("visit_ce", "brier")}} for c in cases]}


def run(args):
    summary = summarize(*(json.loads((args.run / part / "report.json").read_text(encoding="utf-8"))
                          for part in ("infer", "wave", "fit")))
    payload = json.dumps(summary, indent=2, allow_nan=False)
    if args.out:
        with args.out.open("x", encoding="utf-8") as out:
            out.write(payload + "\n")
    print(payload)
    return 0
