"""GPU 门、单因素训练矩阵与采样边界，测试不需要显卡。"""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from league import gpu_metrics as metrics
from league import gpu_report
from league.train import vc_runtime  # noqa: F401

try:
    import torch
except ImportError:
    torch = None

if torch is not None:
    from league.train import gpu_fit as fit
    import numpy as np


class Telemetry(unittest.TestCase):
    @unittest.skipUnless(os.name == "posix" and shutil.which("bash"), "requires POSIX bash")
    def test_dispatch_and_failure_status_without_a_gpu(self):
        script = Path(__file__).resolve().parents[2] / "tools" / "league" / "gpu_batch.sh"
        stub = """
            function git { :; }
            function ./solo { echo "$SOLOSTONE_GPU $SOLOSTONE_ORT_DEVICE $*"; return "$result"; }
            result=$2
            source "$1" private/test
        """
        for code in (0, 23):
            with tempfile.TemporaryDirectory() as folder:
                run = subprocess.run(["bash", "-c", stub, "_", str(script), str(code)], cwd=folder,
                                     capture_output=True, text=True, timeout=10)
                self.assertEqual(run.returncode, code, run.stderr)
                status = (Path(folder) / "private/test/status.txt").read_text().strip()
                self.assertEqual(status, "preflight exit=23" if code else "complete exit=0")
                self.assertIn("1 cuda trainer gpu-preflight", run.stdout)
                if code:
                    self.assertNotIn("gpu-fit", run.stdout)
                else:
                    self.assertIn("1 cuda trainer gpu-fit", run.stdout)
                    self.assertNotIn("--cpu-smoke", run.stdout)

    def test_report_never_combines_different_devices_or_models(self):
        infer = dict(mode="cuda", passed=True, sha256={"model.onnx": "a", "model.pt": "b"},
                     data={"corpus_sha256": "c"})
        wave = dict(mode="cuda", complete=True, model_sha256="a")
        fit = dict(cpu_smoke=True, complete=True, model_sha256="b", corpus_sha256="c")
        with self.assertRaisesRegex(ValueError, "mixed"):
            gpu_report.summarize(infer, wave, fit)
        fit.update(cpu_smoke=False, model_sha256="different")
        with self.assertRaisesRegex(ValueError, "mismatch"):
            gpu_report.summarize(infer, wave, fit)
        fit.update(complete=False)
        with self.assertRaisesRegex(ValueError, "incomplete"):
            gpu_report.summarize(infer, wave, fit)

    def test_sampling_and_cpu_no_driver(self):
        with patch.object(metrics, "_sample", side_effect=[("card", "driver", 13, 80, 20),
                                                          ("card", "driver", 50, 80, 40)]) as read:
            with metrics.GpuMonitor(enabled=False) as cpu:
                self.assertEqual(cpu.result(), {"enabled": False})
            read.assert_not_called()
            with metrics.GpuMonitor() as gpu:
                pass
            self.assertEqual(gpu.result()["peak_used_mib"], 50)
            self.assertEqual(gpu.result()["median_util_pct"], 30)

    def test_reject_ambiguous_gpu_or_missing_readings(self):
        row = "GPU, 1, 5, 20, 50"
        for bad in ("", row + "\n" + row, "GPU, 1, 20, 10, 50", "GPU, 1, 2, 10, N/A", "GPU, 1, 2, 10, nan"):
            with patch.object(metrics.subprocess, "run", return_value=SimpleNamespace(stdout=bad)):
                with self.assertRaises((ValueError, RuntimeError)):
                    metrics._sample()


@unittest.skipIf(torch is None, "requires torch")
class FitBenchmark(unittest.TestCase):
    def test_fixed_matrix(self):
        cases = fit.matrix(False)
        self.assertEqual([c[0] for c in cases[:3]], [128, 256, 512])
        self.assertEqual(cases[1], (256, False, True, False))
        self.assertEqual(len(set(cases)), 6)
        for case in cases:
            self.assertEqual(sum(x != y for x, y in zip(case, cases[1])), int(case != cases[1]))

    def test_missing_gpu_or_too_few_samples(self):
        parser = argparse.ArgumentParser()
        fit.register(parser.add_subparsers())
        args = parser.parse_args(["gpu-fit", "--corpus", "missing", "--model", "missing", "--out", "unused"])
        with patch.object(torch.cuda, "is_available", return_value=False):
            with self.assertRaisesRegex(RuntimeError, "CUDA"):
                args.work(args)
        args.cpu_smoke = True
        args.decisions = 31
        with self.assertRaisesRegex(ValueError, "decisions"):
            args.work(args)

    def test_require_finite_observed_gradients_across_steps(self):
        stats = np.ones((2, 6))
        stats[0, 3] = 0
        fit._check_gradients(stats)
        stats[1, 3] = 0
        with self.assertRaisesRegex(ValueError, "gradient"):
            fit._check_gradients(stats)
        stats[1, 3] = np.nan
        with self.assertRaisesRegex(ValueError, "non-finite"):
            fit._check_gradients(stats)
