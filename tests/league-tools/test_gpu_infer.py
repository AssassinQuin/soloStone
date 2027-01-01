"""批推理的准入、节点证据、对拍与计时口径。CPU 冒烟不依赖显卡。"""
import argparse
import importlib.util
import json
import os
from pathlib import Path
import sys
from types import SimpleNamespace
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from league.train import vc_runtime  # noqa: F401
from league_case import LeagueCase

try:
    import numpy as np
    import torch
except ImportError:
    torch = None

if torch is not None:
    from league.train import gpu_infer as gpu


@unittest.skipIf(torch is None, "requires training environment")
class GpuInference(LeagueCase):
    def arguments(self, *extra):
        parser = argparse.ArgumentParser()
        gpu.register(parser.add_subparsers())
        return parser.parse_args(["gpu-infer", "--model", str(self.tmp_path / "m"),
                                  "--corpus", str(self.tmp_path / "corpus.json"),
                                  "--out", str(self.tmp_path / "out"), *extra])

    def test_defaults_and_strict_lock(self):
        args = self.arguments()
        self.assertEqual(args.batches, [1, 8, 32, 64, 128, 256])
        self.assertFalse(args.cpu_smoke)
        with patch.object(gpu.corpus, "verify", return_value=SimpleNamespace(strict=False)):
            with self.assertRaisesRegex(ValueError, "strict admission"):
                gpu._inputs(args, None, None, None)

    def test_gpu_must_run_matrix_nodes_and_no_cpu_computation(self):
        def node(provider, op):
            return dict(cat="Node", args=dict(provider=provider, op_name=op))
        matrix = node(gpu.CUDA, "MatMul")
        shape = node(gpu.CPU, "Shape")
        self.assertEqual(gpu._nodes([matrix, shape], gpu.CUDA)[gpu.CUDA]["MatMul"], 1)
        for events in ([], [shape], [node(gpu.CUDA, "MemcpyFromHost")],
                       [matrix, node(gpu.CPU, "MatMul")], [matrix, node(gpu.CPU, "Softmax")],
                       [matrix, node(None, "Gemm")]):
            with self.subTest(events=events), self.assertRaises(ValueError):
                gpu._nodes(events, gpu.CUDA)

    def test_legality_and_each_head(self):
        reference = dict(logits=np.array([[1., 2., 99.], [3., 4., 5.], [0., 0., 0.]]),
                         value=np.zeros(3), unseen=np.zeros(3, dtype=np.int64))
        outputs = {k: v.copy() for k, v in reference.items()}
        outputs["logits"][0, 0] = 3.
        outputs["value"][1] = .125
        outputs["unseen"][2] = 2
        legal = np.array([[True, True, False], [True, False, False], [False, False, False]])
        gaps, changed, choices = gpu._compare(reference, outputs, legal)
        self.assertEqual(gaps, dict(logits=2., value=.125, unseen=2.))
        self.assertEqual((changed, choices), (1, 1))
        for bad in (np.full(3, np.nan), np.full(3, np.inf), np.ones((3, 1))):
            with self.assertRaises(ValueError):
                gpu._compare(reference, dict(outputs, value=bad), legal)

    def test_tail_batch_and_timing_exclude_warmup_and_padding(self):
        args = self.arguments("--cpu-smoke")
        calls = []
        def infer(names, part):
            calls.append(part["card"].tolist())
            return [part["card"], np.zeros(len(part["card"]), dtype=np.int64)]
        cards = np.array([[0., 1.], [1., 2.], [3., 4.]])
        feeds = dict(card=cards, is_action=np.ones_like(cards))
        reference = dict(logits=cards, unseen=np.zeros(3, dtype=np.int64))
        with patch.object(gpu, "perf_counter_ns", side_effect=[0, 1000000, 1000000, 3000000] * 3):
            result = gpu._measure(SimpleNamespace(run=infer), feeds, reference, 2, args)
        self.assertEqual(calls[args.warmup:], [cards[:2].tolist(), cards[2:].tolist()] * 3)
        self.assertEqual(result["p95_ms"], 2.)
        self.assertEqual(result["median_decisions_per_second"], 1000.)
        self.assertEqual(result["fill_ratio"], .75)
        self.assertTrue(result["passed"])

    @unittest.skipUnless(importlib.util.find_spec("onnxruntime"), "requires onnxruntime")
    def test_no_silent_provider_fallback_or_short_runs(self):
        import onnxruntime as ort
        with patch.object(ort, "get_available_providers", return_value=[gpu.CPU]):
            with self.assertRaisesRegex(ValueError, "CUDAExecutionProvider unavailable"):
                gpu.run(self.arguments())
        with self.assertRaisesRegex(ValueError, "repeats"):
            gpu.run(self.arguments("--cpu-smoke", "--repeats", "2"))
        self.assertFalse((self.tmp_path / "out").exists())

    @unittest.skipUnless(importlib.util.find_spec("onnxruntime") and importlib.util.find_spec("onnx"),
                         "requires onnx and onnxruntime")
    def test_cpu_smoke_with_exported_checkpoint_and_validation_only(self):
        from test_train import write_seeded
        from league.train.model import Net, export
        from league.train.checkpoints import save_model
        self.enterContext(patch.dict(os.environ, SOLOSTONE_SAMPLE_CACHE=str(self.tmp_path / "cache")))
        self.addCleanup(torch.set_float32_matmul_precision, torch.get_float32_matmul_precision())
        self.addCleanup(torch.set_num_threads, torch.get_num_threads())
        torch.set_num_threads(1)
        args = self.arguments("--cpu-smoke", "--batches", "1,2", "--limit", "3")
        gpu.corpus.freeze(args.corpus, [write_seeded(self.tmp_path / "data")], [], .5, True)
        locked = gpu.corpus.verify(args.corpus)
        samples = locked.load()
        _, validation, *_ = locked.divide(samples)
        with torch.random.fork_rng(devices=[]):
            torch.manual_seed(0)
            model = Net(len(samples.vocab), dim=8, heads=2, layers=1, decks=len(samples.arch_names))
        split = dict(rule="hash", mod=locked.mod, below=locked.below, **locked.split_identity())
        save_model(model, args.model.with_suffix(".pt"), samples.vocab, samples.arch_names, split=split)
        model.loss_mode = True
        export(model, args.model.with_suffix(".onnx"), samples.vocab, samples.arch_names)
        self.assertTrue(model.loss_mode)
        self.assertEqual(args.work(args), 0)
        report = json.loads((args.out / "report.json").read_text(encoding="utf-8"))
        self.assertEqual(report["mode"], "cpu-smoke")
        self.assertTrue(set(report["data"]["indices"]) <= set(validation))
        self.assertEqual([r["calls"] for r in report["results"]], [3, 2])
        for row in report["results"]:
            self.assertFalse(row["gpu"]["enabled"])
            self.assertEqual(set(row["max_abs_error"]), set(model.output_names))
        with self.assertRaises(FileExistsError):
            args.work(args)
