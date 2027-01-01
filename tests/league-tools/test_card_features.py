"""共享卡牌特征不改变训练暴露，检查重排、遮蔽、导出。"""
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from league.train import vc_runtime  # noqa: F401

try:
    import torch
except ImportError:
    torch = None

if torch is not None:
    import numpy as np
    from league.train import checkpoints, mechanics
    from league.train.model import Net, export
    from league.train.cli import bench_feeds


@unittest.skipIf(torch is None, "needs torch")
class CardFeatureTests(unittest.TestCase):
    ids = ["EX1_145", "CORE_EX1_145", "EX1_144"]

    def model(self):
        m = Net(len(self.ids), dim=16, layers=1)
        m.enable_mechanics(self.ids)
        m.mark_seen(torch.tensor([0]))
        return m

    def test_mechanic_does_not_grant_exposure(self):
        m = self.model()
        self.assertTrue(torch.equal(m.static_cards[0], m.static_cards[1]))
        self.assertFalse(torch.equal(m.static_cards[0], m.static_cards[2]))
        self.assertEqual(m.seen.tolist(), [1, 0, 0])
        self.assertFalse(m.shared_cards()[-1].any())
        self.assertTrue(torch.equal(m.shared_cards()[1], m.effect(m.static_cards)[1]))
        self.assertNotEqual(mechanics.features({"text": "Deal $3 damage."}),
                            mechanics.features({"text": "Deal $3 damage to the enemy hero."}))

    def test_mask_synchronizes_actions_and_state(self):
        m = self.model()
        batch = {k: torch.from_numpy(v) for k, v in bench_feeds(np.random.default_rng(13), 1, 3, 1).items()}
        for key in ("card", "card2", "a_card", "a_card2"):
            batch[key].zero_()
        result = m(**batch, card_mask_seed=torch.tensor([11]), card_mask_rate=1.)
        result[0].sum().backward()
        self.assertEqual(m.card.weight.grad.abs().sum().item(), 0.)
        self.assertGreater(m.effect.weight.grad.abs().sum().item(), 0.)
        for key in ("card", "card2", "a_card", "a_card2"):
            batch[key].fill_(1)
        other = m.eval()(**batch)
        self.assertTrue(torch.equal(result[0], other[0]))
        self.assertEqual(result[-1].item(), 0)
        self.assertGreater(other[-1].item(), 0)

    def test_contract_alignment_and_tampering(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "m.pt"
            m = self.model()
            checkpoints.save_model(m, path, self.ids, ["a"])
            rebuilt = checkpoints.load_model(path, "cpu", card_ids=self.ids[::-1], arch_names=["a"])
            torch.testing.assert_close(m.shared_cards()[:-1].flip(0), rebuilt.shared_cards()[:-1])
            self.assertEqual(rebuilt.seen.tolist(), [0, 0, 1])
            saved = checkpoints.read_checkpoint(path)
            saved["mechanics"]["table_sha256"] = "broken"
            torch.save(saved, path)
            with self.assertRaisesRegex(ValueError, "contract"):
                checkpoints.load_model(path, "cpu")
