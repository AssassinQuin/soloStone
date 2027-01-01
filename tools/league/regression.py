"""快照内的 proof 分片与 unittest 计时。日志时戳由 logsetup 统一写入。"""
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import re
import subprocess
import sys
import time
import unittest


def partition(names, jobs):
    # 大组的相对权重只影响调度。共享同一个组名的多个方法必须在同一个进程执行。
    weights = {"league-samples": 210, "audit-loop-limits": 125, "league-determinism": 105,
               "league-search-invariants": 65, "replay-combo": 40, "league-search": 36,
               "blood-dk-line": 35, "illusionist-rogue-line": 26, "game-log": 24,
               "league-bank": 20, "audit-memory": 20, "league-selfplay": 19}
    unique = list(dict.fromkeys(names))
    if jobs == 1:
        return [unique]
    groups = [[] for _ in range(min(jobs, len(unique)))]
    costs = [0] * len(groups)
    for name in sorted(unique, key=lambda n: -weights.get(n, 1)):
        i = costs.index(min(costs))
        groups[i].append(name)
        costs[i] += weights.get(name, 1)
    return [sorted(group) for group in groups]


def valid_worker(names, code, lines):
    expected = f"PASS {len(names)} league proofs ({', '.join(dict.fromkeys(names))})"
    return code == 0 and lines == [expected]


def tool_process(python, stage):
    # Python 测试会故意输出 FAIL 样例，单独标记以免污染 proof 汇总。
    command = [python, "-I", "-B", "-u", __file__, stage]
    ran = ok = False
    with subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True) as proc:
        for line in proc.stdout:
            line = line.rstrip()
            if re.match(r"^Ran [1-9][0-9]* tests? in ", line):
                ran = True
            if ran and (line == "OK" or line.startswith("OK (")):
                ok = True
            print(f"python: {line}", flush=True)
    if proc.returncode or not ok:
        print(f"FAIL python {stage} exit={proc.returncode} summary={ok}", flush=True)
        return 1
    return proc.returncode


def proofs(jobs, python=None):
    header, *names = sys.stdin.read().splitlines()
    if not names or not header.startswith("workers "):
        raise ValueError("missing proof manifest")
    count = Counter(names)
    capacity = int(header.split()[1])
    groups = partition(names, capacity if jobs == "auto" else int(jobs))
    dll = Path(os.environ["SOLOSTONE_BUILD_CACHE"]) / "artifacts/bin/LeagueProof/release/LeagueProof.dll"
    start = time.monotonic()
    print(f"proofs: {len(names)} methods, {len(groups)} workers", flush=True)

    def worker(group):
        command = ["dotnet", str(dll), "--shard", *(f"--{name}-only" for name in group)]
        summaries = []
        times = []
        with subprocess.Popen(command, stdout=subprocess.PIPE, text=True) as proc:
            for line in proc.stdout:
                line = line.rstrip()
                if line.startswith("FAIL") or (line.startswith("PASS ") and " league proofs" in line):
                    summaries.append(line)
                    if line.startswith("PASS "):
                        continue
                print(line, flush=True)
                if line.startswith("proof PASS "):
                    _, _, name, seconds = line.split()
                    times.append((float(seconds[:-1]), name))
        methods = [name for name in group for _ in range(count[name])]
        if not valid_worker(methods, proc.returncode, summaries) or Counter(n for _, n in times) != Counter(methods):
            print(f"FAIL worker {group[0]} exit={proc.returncode} completed={len(times)}/{len(methods)}", flush=True)
            return None
        return times

    # SDK 金丝雀只编译自己的临时工程，不写共享构建缓存。小容器和串行复测不叠加内存峰值。
    stages = ("learning", "main") if python and capacity >= 4 and len(groups) > 1 else ()
    with ThreadPoolExecutor(len(groups) + len(stages)) as pool:
        background = [pool.submit(tool_process, python, stage) for stage in stages]
        results = list(pool.map(worker, groups))
        report("proofs", start, [item for group in results if group for item in group], sys.stdout)
    if any(group is None for group in results):
        return 1
    print(f"PASS {len(names)} league proofs", flush=True)
    if background:
        return int(any(job.result() for job in background))
    return tool_process(python, "all") if python else 0


def report(label, start, times, stream):
    slow = ", ".join(f"{name} {seconds:.3f}s" for seconds, name in sorted(times, reverse=True)[:5])
    print(f"timing: {label} {time.monotonic() - start:.3f}s | slowest: {slow}", file=stream, flush=True)


class TimedResult(unittest.TextTestResult):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, **kwargs)
        self.times = []

    def counts(self):
        return tuple(map(len, (self.errors, self.failures, self.unexpectedSuccesses,
                               self.expectedFailures, self.skipped)))

    def startTest(self, test):
        super().startTest(test)
        self.before = self.counts()
        self.started = time.monotonic()
        print(f"tool START {test.id()}", file=self.stream, flush=True)

    def stopTest(self, test):
        elapsed = time.monotonic() - self.started
        self.times.append((elapsed, test.id()))
        labels = ("ERROR", "FAIL", "XPASS", "XFAIL", "SKIP")
        status = next((s for s, a, b in zip(labels, self.before, self.counts()) if b > a), "PASS")
        print(f"tool {status} {test.id()} {elapsed:.6f}s", file=self.stream, flush=True)
        super().stopTest(test)


def run_suite(suite, stream):
    return unittest.TextTestRunner(stream=stream, verbosity=0, resultclass=TimedResult).run(suite)


class ToolsLoader(unittest.TestLoader):
    def __init__(self, stage):
        super().__init__()
        self.stage = stage

    def loadTestsFromTestCase(self, case):
        # 训练 200 轮的独立验证只在一个进程执行，其余模块维持 unittest 的夹具顺序。
        learning = case.__module__ == "test_train" and case.__name__ == "Learning"
        if self.stage in ("learning", "main") and learning != (self.stage == "learning"):
            return self.suiteClass()
        return super().loadTestsFromTestCase(case)

    def loadTestsFromModule(self, module, *args, **kwargs):
        # 只有 check 在 SDK 快照完整执行本模块并成功后才进入 tools 阶段。
        if self.stage == "tools" and module.__name__ == "test_build_inputs":
            return self.suiteClass()
        return super().loadTestsFromModule(module, *args, **kwargs)


def tools(stage):
    start = time.monotonic()
    for key in ("OMP_NUM_THREADS", "MKL_NUM_THREADS", "OPENBLAS_NUM_THREADS"):
        os.environ[key] = "1"
    print(f"timing: {stage} discovery started", flush=True)
    loader = ToolsLoader(stage)
    pattern = {"sdk": "test_build_inputs.py", "learning": "test_train.py"}.get(stage, "test_*.py")
    suite = loader.discover("tests/league-tools", pattern=pattern)
    print(f"timing: {stage} discovery {time.monotonic() - start:.3f}s", flush=True)
    result = run_suite(suite, sys.stdout)
    report(stage, start, result.times, sys.stdout)
    return int(not result.testsRun or not result.wasSuccessful())


if __name__ == "__main__":
    if sys.argv[1] == "proofs":
        sys.exit(proofs(*sys.argv[2:]))
    sys.exit(tools(sys.argv[1]))
