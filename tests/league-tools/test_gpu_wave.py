"""单树基线的设备证据、统计和实验轮次。只用合成汇总行。"""
import contextlib
import io
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from league import gpu_wave as wave

ARGS = ["--model", "test.onnx", "--out", "unused"]
CUDA = "ort: CUDA execution provider enabled for test.onnx\n"
LOG = """policies: mcts; games 1, seeds 9731201..9731201, first player alternates
finished 1 of 1; player 1 won 1, player 2 won 0, tied 0
blank plays 0 on 0 cards without behaviour
mcts: 10 searchable decisions, 1 fell back to the first legal action (10.0%), the tree picked in 9 (90.0%), attempts 640, root visits 576 overall (57.6 of 64 per decision), 400 ms total (40.0 ms per decision); segments clone 1 / world 2 / tree 3 / encode 4 / eval 390 ms (disjoint); void simulations 64 (clone 0 / eval 0 / install 0 / act 0 / root 0); refused leaves 32 (dead ends 32 / truncated 0 / illegal values 0); wave size 8; overflow decisions 0; internal faults 0 in 0 kinds
inference rows: requested 100, inferred 75, reused 25
"""


class WaveTest(unittest.TestCase):
    def test_metrics(self):
        result = wave.parse_run(CUDA + LOG, wave.arguments(ARGS), 8, 2)
        self.assertEqual(result["tree_picks_per_s"], 4.5)
        self.assertEqual(result["refusal_rate"], .05)
        self.assertEqual(result["reuse_rate"], .25)
        self.assertEqual(result["fallback_rate"], .1)
        self.assertEqual(result["segments_ms"]["eval"], 390)

    def test_provider_evidence(self):
        for evidence in ("", CUDA.replace("test", "other"), CUDA + "ort: CUDA provider unavailable\n",
                         "falling back to CPU\n" + CUDA):
            with self.subTest(evidence=evidence), self.assertRaises(ValueError):
                wave.parse_run(evidence + LOG, wave.arguments(ARGS), 8, 2)
        cpu = wave.arguments(ARGS + ["--cpu-smoke"])
        self.assertEqual(wave.parse_run(LOG, cpu, 8, 1)["provider"], [])
        with self.assertRaises(ValueError):
            wave.parse_run(CUDA + LOG, cpu, 8, 1)

    def test_reject_invalid_runs(self):
        for key, replacement in (("seeds 9731201", "seeds 9731200"), ("finished 1", "finished 0"),
                                 ("blank plays 0", "blank plays 1"), ("faults 0", "faults 2"),
                                 ("wave size 8", "wave size 4"), ("of 64", "of 32"),
                                 ("reused 25", "reused 24"), ("inference rows", "other")):
            with self.subTest(key=key), self.assertRaises(ValueError):
                wave.parse_run(CUDA + LOG.replace(key, replacement), wave.arguments(ARGS), 8, 2)

    def test_minimum_repeats(self):
        with contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
            wave.arguments(ARGS + ["--repeats", "2"])

    def test_custom_matchup_reaches_simulator_and_report(self):
        defaults = wave.arguments(ARGS)
        self.assertEqual((defaults.deck, defaults.opponent), ("db69f7397791", "953d43b55ac7"))
        with tempfile.TemporaryDirectory() as tmp, patch.dict("os.environ", SOLOSTONE_BUILD_CACHE=tmp), \
                patch.object(wave, "digest", return_value="hash"), patch("subprocess.Popen") as popen, \
                contextlib.redirect_stdout(io.StringIO()):
            out = Path(tmp) / "custom"
            process = popen.return_value.__enter__.return_value
            process.wait.return_value = 0
            process.stdout = [LOG]
            with patch.object(wave, "WAVES", (8,)):
                wave.main(["--model", "test.onnx", "--out", str(out), "--cpu-smoke",
                           "--deck", defaults.opponent, "--opponent", defaults.deck])
            report = json.loads((out / "report.json").read_text())
            command = popen.call_args.args[0]
            for key, expected in (("deck", defaults.opponent), ("opponent", defaults.deck)):
                self.assertEqual(command[command.index("--" + key) + 1], expected)
                self.assertEqual(report[key], expected)

    def test_schedule_and_failure_report(self):
        def fake_run(args, dll, width, index, env):
            self.assertEqual(env["SOLOSTONE_ORT_DEVICE"], "cpu" if args.cpu_smoke else "cuda")
            return wave.parse_run((("" if args.cpu_smoke else CUDA) + LOG).replace("wave size 8", f"wave size {width}"),
                                  args, width, [100, 1, 2, 3][index])

        with tempfile.TemporaryDirectory() as tmp, patch.dict("os.environ", SOLOSTONE_BUILD_CACHE=tmp), \
                patch.object(wave, "digest", return_value="hash"), patch.object(wave, "run", side_effect=fake_run) as run, \
                contextlib.redirect_stdout(io.StringIO()):
            out = Path(tmp) / "gpu"
            cli = ["--model", "test.onnx", "--out", str(out)]
            wave.main(cli)
            self.assertEqual(run.call_count, 12)
            report = json.loads((out / "report.json").read_text())
            self.assertTrue(report["complete"])
            self.assertEqual(list(report["waves"]), ["4", "8", "32"])
            for group in report["waves"].values():
                self.assertEqual(group["warmup"]["wall_s"], 100)
                self.assertEqual(group["summary"]["median_wall_s"], 2)
                self.assertEqual(group["summary"]["p95_wall_s"], 3)
            with self.assertRaises(FileExistsError):
                wave.main(cli)
            wave.main(cli[:-1] + [str(out.parent / "cpu"), "--cpu-smoke"])
            self.assertEqual(run.call_count, 15)
            run.side_effect = RuntimeError("provider unavailable")
            failed = out.parent / "failed"
            with self.assertRaises(RuntimeError):
                wave.main(cli[:-1] + [str(failed)])
            self.assertFalse(json.loads((failed / "report.json").read_text())["complete"])
