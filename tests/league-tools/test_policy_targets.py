"""训练和验证共用有效动作、换牌来源与时间窗口。"""
import math
import unittest
from types import SimpleNamespace
from unittest.mock import patch

from league_case import LeagueCase
from test_train import CPU, MISSING, np, synthetic, torch

if torch is not None:
    from league.train import batches as B, reporting


@unittest.skipIf(torch is None, MISSING)
class PolicyTargets(LeagueCase):
    def test_strict_rejects_entire_fallback_game(self):
        s = synthetic(12, games=3)
        s.quality = np.full(3, B.QUALITY_KNOWN, dtype=np.uint16)
        s.quality[1] |= B.QUALITY_SEARCH_FALLBACK
        train, _, admitted, report = B.sample_partition(s, np.zeros(3, dtype=bool), strict=True)
        np.testing.assert_array_equal(admitted, [True, False, True])
        np.testing.assert_array_equal(train, np.flatnonzero(s.game != 1))
        self.assertEqual(report["reasons"]["search_fallback"], {"records": 1, "decisions": 4})

    def test_missing_roots_legacy_and_refused_are_not_clean_search(self):
        s = synthetic(20, games=5)
        s.quality = np.full(5, B.QUALITY_KNOWN | B.QUALITY_SEARCH_AUDITED, dtype=np.uint16)
        s.quality[0] = B.QUALITY_KNOWN
        s.quality[2] |= B.QUALITY_SEARCH_REFUSED
        s.kind[:] = 1
        s.label[:] = -2
        s.actions[:] = 2
        s.value[:] = .7
        s.value[s.game == 1] = np.nan
        s.actions[s.game == 3] = 1
        s.value[s.game == 3] = np.nan
        s.value[s.game == 4] = 1.1
        _, _, admitted, report = B.sample_partition(s, np.zeros(5, dtype=bool), strict=True)
        np.testing.assert_array_equal(admitted, [False, False, False, True, False])
        self.assertEqual(report["reasons"]["missing_root"]["records"], 2)
        self.assertEqual(report["reasons"]["search_refused"]["records"], 1)
        self.assertEqual(report["reasons"]["search_unaudited"]["records"], 1)

    def test_constant_belief_and_selected_epoch_are_visible(self):
        s = synthetic(20, games=5)
        s.first[:] = 1
        t = B.targets(s)
        t.belief_row[:] = 0
        coverage = reporting.coverage(s, t, np.arange(s.decisions))
        self.assertEqual(coverage["always first accuracy"], 1)
        self.assertEqual(coverage["warnings"], ["single_first_seat", "constant_belief_position"])
        t.has_belief[:] = False
        self.assertIsNone(reporting.coverage(s, t, np.arange(s.decisions))["always first accuracy"])
        history = [{"epoch": 26, "brier": .12857}, {"epoch": 39, "brier": .14488}]
        stats = reporting.brier_history(history, history[1])
        self.assertEqual(stats["min brier epoch"], 26)
        self.assertEqual(stats["selected held-out brier"], .14488)
        self.assertEqual(reporting.json_metrics([{"agreement": math.nan}]), [{"agreement": None}])

    def test_only_real_choices_scale_policy_gradient(self):
        # 一条搜索、一条示范有两个选项，另两条被迫执行，最后一条搜索失败。
        batch = SimpleNamespace(
            action_mask=torch.tensor([[1, 1], [1, 1], [1, 0], [1, 0], [1, 1]]),
            label=torch.tensor([-2, 1, -2, 0, -2]), mulligan=torch.zeros(5),
            visit_target=torch.tensor([[1., 0.], [0., 0.], [1., 0.], [0., 0.], [0., 0.]]),
            sample_weight=torch.full((5,), .125))
        logits = torch.zeros(5, 2, requires_grad=True)
        loss = B._policy_loss({"logits": logits}, batch)
        self.assertAlmostEqual(loss.item(), math.log(2))
        loss.backward()
        np.testing.assert_allclose(logits.grad.numpy(), [[-.25, .25], [.25, -.25], [0, 0], [0, 0], [0, 0]])
        self.assertEqual(B._masked_mean(torch.tensor([2.]), torch.ones(1), torch.tensor([.25])).item(), 2)
        self.assertEqual(B._masked_mean(torch.tensor([2.]), torch.ones(1), torch.zeros(1)).item(), 0)

    def test_buckets_cover_once_without_empty_or_oversize_batches(self):
        for size in (1, 4, 8, 16, 32, 64, 512):
            n = 64 * size + size // 2
            for mulligans in (0, n // 20, n - 1, n):
                with self.subTest(size=size, mulligans=mulligans):
                    idx = np.arange(n)
                    parts = B.bucketed(idx, np.ones(n), (idx >= mulligans).astype(int), size)
                    self.assertEqual([len(p) for p in parts], [size] * 64 + ([size // 2] if size > 1 else []))
                    np.testing.assert_array_equal(np.sort(np.concatenate(parts)), idx)

    def test_keep_ignores_self_play_not_experts(self):
        s = synthetic(12, games=3)
        # 同一份样本中，局 0 的换牌来自自博弈，局 1 的换牌有外部答案。
        s.phase[[0, 4]] = 0
        s.label[3], s.visits[3] = -2, np.array([1, 2, 0])
        rows = np.array([0, 4, 8])
        np.testing.assert_array_equal(B.keep_rows(s, rows), [False, True, True])
        batch = B.Batch(s, s.row_kinds(), rows, CPU)
        logits = torch.zeros(3, B.HAND_ROWS, requires_grad=True)
        B._keep_loss({"keep": logits}, batch).backward()
        self.assertEqual(logits.grad[0].abs().sum().item(), 0)
        self.assertGreater(logits.grad[1:].abs().sum().item(), 0)
        self.assertEqual(B.mulligan_row(logits.detach().numpy(), s, rows, np.ones(3, bool))["decisions"], 2)

    def test_horizon_uses_finished_games_and_global_turn_windows(self):
        s = synthetic(12, games=12)
        s.first[:] = 1
        s.kind[:] = 1
        s.turn[:] = 3
        s.turns[:] = [3, 4, 5, 6, 9, 10, 2, 3, 3, 3, 3, 3]
        s.winner[:] = [1, 2, 1, 1, 1, 1, 1, 0, 1, 1, 1, 1]
        s.finished[8] = 0
        s.kind[9] = 0
        s.first[10] = 2
        s.seat[11] = 2
        s.first[11] = 2
        t = B.targets(s, horizon=True)
        np.testing.assert_array_equal(t.has_horizon, [True] * 6 + [False] * 5 + [True])
        np.testing.assert_array_equal(t.horizon[:6], [
            [1, 0, 1, 1], [0, 1, 0, 0], [0, 0, 1, 1],
            [0, 0, 0, 1], [0, 0, 0, 1], [0, 0, 0, 0]])
        np.testing.assert_array_equal(t.horizon[11], [0, 1, 0, 0])
        batch = B.Batch(s, s.row_kinds(), np.arange(12), CPU, t)
        estimates = torch.full((12, 4), .5, requires_grad=True)
        loss = B._horizon_loss({"horizon": estimates}, batch)
        self.assertAlmostEqual(loss.item(), math.log(2), places=6)
        loss.backward()
        self.assertEqual(estimates.grad[6:11].abs().sum().item(), 0)
        self.assertGreater(estimates.grad[0].abs().sum().item(), 0)
        with patch.object(B, "predict", return_value={"horizon": estimates.detach().numpy()}):
            score = B.score(None, s, s.row_kinds(), np.arange(12), CPU, t=t)
        self.assertEqual(score["horizon"], {"decisions": 7, "brier": [.25] * 4})
