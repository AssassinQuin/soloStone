"""挂载容器内的单树波宽基线。每轮新开 LeagueSim，计时含启动和模型加载。"""
import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import re
from statistics import median
import subprocess
import sys
import time

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from league.gpu_metrics import GpuMonitor

WAVES = (4, 8, 32)
DECK, OPPONENT = "db69f7397791", "953d43b55ac7"
FIXED = {"SOLOSTONE_ROOT_NOISE": "0", "SOLOSTONE_PICK_TEMP": "0", "SOLOSTONE_GUMBEL": "0"}


def arguments(argv):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True, help="新建实验目录")
    parser.add_argument("--deck", default=DECK, help="己方固定牌表键")
    parser.add_argument("--opponent", default=OPPONENT, help="对方固定牌表键")
    parser.add_argument("--games", type=int, default=1)
    parser.add_argument("--seed", type=int, default=9731201)
    parser.add_argument("--repeats", type=int)
    parser.add_argument("--cpu-smoke", action="store_true", help="CPU 只验流程，默认每档一次，不预热")
    args = parser.parse_args(argv)
    if args.repeats is None:
        args.repeats = 1 if args.cpu_smoke else 3
    if args.repeats < (1 if args.cpu_smoke else 3):
        parser.error("GPU 至少重复三次，CPU 快测至少一次")
    if args.games < 1 or args.seed < 0 or args.seed + args.games - 1 > 2147483647:
        parser.error("局数或种子范围无效")
    return args


def parse_run(log, args, wave, seconds):
    """解析 Program.PrintRunSummary 和 MctsSummary。计数缺失时拒绝生成吞吐。"""
    provider = [line for line in log.splitlines() if line.startswith("ort:")]
    expected = [] if args.cpu_smoke else [f"ort: CUDA execution provider enabled for {args.model.name}"]
    if provider != expected or "falling back to CPU" in log:
        raise ValueError(f"unexpected ORT provider evidence: {provider}")

    def counts(pattern):
        matches = list(re.finditer(pattern, log, re.MULTILINE))
        if len(matches) != 1:
            raise ValueError(f"missing or duplicate simulator metric: {pattern}")
        return tuple(map(int, matches[0].groups()))

    games, start, end = counts(r"^policies: .*; games (\d+), seeds (\d+)\.\.(\d+),")
    if (games, start, end) != (args.games, args.seed, args.seed + args.games - 1):
        raise ValueError("schedule mismatch")
    if counts(r"^finished (\d+) of (\d+);") != (games, games) or counts(r"^blank plays (\d+) on") != (0,):
        raise ValueError("unfinished game or blank plays")
    decisions, fallback, built, attempts, visits, sims, ms = counts(
        r"^mcts: (\d+) searchable decisions, (\d+) fell back .* the tree picked in (\d+) .*"
        r"attempts (\d+), root visits (\d+) overall .* of (\d+) per decision\), (\d+) ms total")
    segments = counts(r"; segments clone (\d+) / world (\d+) / tree (\d+) / encode (\d+) / eval (\d+) ms")
    void, refused, width, overflow, faults = counts(
        r"; void simulations (\d+) .*; refused leaves (\d+) .*; wave size (\d+); overflow decisions (\d+); internal faults (\d+) in")
    requested, inferred, reused = counts(r"^inference rows: requested (\d+), inferred (\d+), reused (\d+)$")
    if width != wave or sims != 64 or faults or overflow:
        raise ValueError("unexpected wave, budget, internal faults or overflow")
    if not (built and visits and attempts and built + fallback == decisions and refused <= attempts
            and inferred and inferred + reused == requested and seconds > 0):
        raise ValueError("empty or inconsistent simulator counters")
    return dict(provider=provider, wall_s=seconds, search_ms=ms,
                segments_ms=dict(zip(("clone", "world", "tree", "encode", "eval"), segments)),
                decisions=decisions, tree_picks=built, fallbacks=fallback, fallback_rate=fallback / decisions,
                attempts=attempts, root_visits=visits, void=void, refused=refused, refusal_rate=refused / attempts,
                requested=requested, inferred=inferred, reused=reused, reuse_rate=reused / requested,
                tree_picks_per_s=built / seconds)


def summary(runs):
    times = sorted(run["wall_s"] for run in runs)
    return dict(median_wall_s=median(times), p95_wall_s=times[math.ceil(.95 * len(times)) - 1],
                median_tree_picks_per_s=median(run["tree_picks_per_s"] for run in runs),
                refusal_rate=sum(r["refused"] for r in runs) / sum(r["attempts"] for r in runs),
                reuse_rate=sum(r["reused"] for r in runs) / sum(r["requested"] for r in runs),
                fallback_rate=sum(r["fallbacks"] for r in runs) / sum(r["decisions"] for r in runs))


def run(args, dll, wave, index, env):
    path = args.out / f"wave-{wave}-{index}.log"
    command = ["dotnet", str(dll), "--deck", args.deck, "--opponent", args.opponent,
               "--seed", str(args.seed), "--games", str(args.games), "--policy", "mcts",
               "--model", str(args.model), "--strict-pool", "--mcts-simulations", "64",
               "--mcts-wave", str(wave)]
    print(f"wave={wave} run={index} log={path}", flush=True)
    with path.open("x", encoding="utf-8") as sink, GpuMonitor(enabled=not args.cpu_smoke) as monitor:
        start = time.perf_counter()
        with subprocess.Popen(command, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                              encoding="utf-8", errors="replace") as process:
            try:
                for line in process.stdout:
                    sink.write(line)
                    if "ort: CUDA provider unavailable" in line:
                        raise RuntimeError(f"CUDA provider unavailable: {path}")
            except BaseException:
                process.kill()
                raise
            if process.wait():
                raise RuntimeError(f"LeagueSim failed ({process.returncode}): {path}")
        elapsed = time.perf_counter() - start
    metrics = parse_run(path.read_text(encoding="utf-8"), args, wave, elapsed)
    return dict(metrics, log=path.name, command=command, gpu=monitor.result())


def digest(path):
    checksum = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            checksum.update(chunk)
    return checksum.hexdigest()


def main(argv=None):
    args = arguments(argv)
    cache = os.environ.get("SOLOSTONE_BUILD_CACHE")
    if not cache:
        raise RuntimeError("run in the mounted container with SOLOSTONE_BUILD_CACHE")
    dll = Path(cache) / "artifacts/bin/LeagueSim/release/LeagueSim.dll"
    settings = dict(FIXED, SOLOSTONE_ORT_DEVICE="cpu" if args.cpu_smoke else "cuda")
    report = dict(mode="cpu-smoke" if args.cpu_smoke else "cuda", settings=settings,
                  model_sha256=digest(args.model), simulator_sha256=digest(dll),
                  deck=args.deck, opponent=args.opponent, seed=args.seed, games=args.games,
                  repeats=args.repeats, waves={}, complete=False)
    args.out.mkdir(parents=True, exist_ok=False)
    try:
        for wave in WAVES:
            group = report["waves"][wave] = {"runs": []}
            for index in range(int(args.cpu_smoke), args.repeats + 1):
                if digest(args.model) != report["model_sha256"] or digest(dll) != report["simulator_sha256"]:
                    raise RuntimeError("model or simulator changed during benchmark")
                metrics = run(args, dll, wave, index, {**os.environ, **settings})
                if index == 0:
                    group["warmup"] = metrics
                else:
                    group["runs"].append(metrics)
            group["summary"] = summary(group["runs"])
            print(json.dumps(group["summary"]), flush=True)
        report["complete"] = True
    except Exception as error:
        report["error"] = str(error)
        raise
    finally:
        (args.out / "report.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
