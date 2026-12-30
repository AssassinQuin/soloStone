"""前推标签的分母、作废边界与评估计数回归。"""
import tempfile
import unittest
from pathlib import Path

from test_train import CPU, VOCAB, decision, np, torch, write_samples
from league.train import readback
from league.train import samples as S

if torch is not None:
    from league.train import batches as B
    from league.train import evaluation as E


@unittest.skipIf(torch is None, "requires the repository's training venv")
class AuditRollout(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.path = Path(directory.name) / "rollout.ls4"
        # K、终结、威胁、崩溃、未完成。与 C# proof 使用同一组边界。
        counts = [(4, 2, 1, 0, 0), (8, 2, 1, 2, 2), (9, 2, 1, 2, 3), (4, 0, 0, 1, 3),
                  (4, 2, 0, 1, 1), (4, 0, 2, 1, 1), (0, 0, 0, 0, 0)]
        decisions = [dict(decision(1, 5, 1, 0, 3, i), roll_k=k, roll=tuple(outcomes))
                     for i, (k, *outcomes) in enumerate(counts)]
        write_samples(self.path, VOCAB, "rollout regression",
                      [dict(finished=1, winner=1, turns=5, stats=[0] * 8, decisions=decisions)],
                      run=dict(rollouts=33, rollout_crashed=7, rollout_unfinished=10))
        self.samples = S.decode(self.path)
        self.targets = B.targets(self.samples)

    def test_targets_use_completed_games_and_keep_the_void_mask(self):
        t = self.targets
        np.testing.assert_array_equal(t.has_roll, [True, True, False, False, True, True, False])
        np.testing.assert_array_equal(t.win_now, [0.5, 0.5, 0, 0, 1, 0, 0])
        np.testing.assert_array_equal(t.lose_soon, [0.25, 0.25, 0, 0, 0, 1, 0])

    def test_invalid_labels_contribute_no_loss(self):
        class Predictor(torch.nn.Module):
            output_names = ("win_now", "lose_soon")

            def forward(self, **inputs):
                size = len(inputs["card"])
                return torch.full((size,), 0.75), torch.full((size,), 0.25)

        model = Predictor()
        kinds = self.samples.row_kinds()
        weights = {name: 1.0 for name in model.output_names}

        def losses(indices):
            batch = B.Batch(self.samples, kinds, np.array(indices), CPU, self.targets)
            return B.loss_of(model, batch, weights)[1]

        valid = losses([0, 1, 4, 5])
        mixed = losses(range(7))
        for head in model.output_names:
            self.assertGreater(valid[head], 0)
            self.assertAlmostEqual(valid[head], mixed[head], places=6)
        self.assertEqual(losses([2, 3, 6]), {"win_now": 0.0, "lose_soon": 0.0})

    def test_diagnostics_count_completed_games_and_pure_labels(self):
        report = readback.readback(self.path)
        self.assertEqual(report.mismatches, [])
        self.assertIn("6 decisions labelled, 2 void; rollouts 33 (completed 16, crashed 7, unfinished 10)",
                      report.summary())
        t = self.targets
        for target, expected in ((t.win_now, [0.5, 0.5, 1, 1, 1, 0, 1]),
                                 (t.lose_soon, [0.25, 0.25, 1, 1, 0, 1, 1])):
            metrics = E._terminal(expected, target, t.has_roll, expected)
            self.assertEqual((metrics["labelled"], metrics["decisions"], metrics["positives"]), (4, 2, 1))
            self.assertEqual(metrics["brier"], 0.0)


if __name__ == "__main__":
    unittest.main()
