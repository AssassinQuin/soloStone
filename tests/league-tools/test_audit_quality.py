"""严格样本准入的二进制、训练损失和留出回归。"""
import contextlib
import io
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from test_train import CPU, VOCAB, decision, np, small_model, torch, write_samples
from league.train import readback
from league.train import samples as S

if torch is not None:
    from league.train import batches as B
    from league.train import cli as C


@unittest.skipIf(torch is None, "requires the repository's training venv")
class AuditQuality(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)

    def test_freeze_defaults_to_strict_with_explicit_opt_out(self):
        with patch.object(C, "freeze", return_value=0) as freeze, patch("league.logsetup.attach"):
            for switches, strict in (([], True), (["--strict-admission"], True), (["--no-strict-admission"], False)):
                C.main(["freeze", "--samples", str(self.root), "--out", str(self.root / "model"), *switches])
                self.assertIs(freeze.call_args.args[0].strict_admission, strict)

    def samples(self):
        # 每个原因在训练侧和留出侧各有一局。另加一局同时打出白板且重演未对齐。
        # 正常局里白板也在手牌和合法清单上，但答案选择另一张牌。
        flags = [3, 6, 2, 11, 19, 1, 27]
        games = []
        for held in (False, True):
            seeds = iter(seed for seed in range(1, 500)
                         if B.holdout_mask([seed], 2, 1, rule="hash")[0] == held)
            for quality in flags:
                seed = next(seeds)
                d = decision(1, 3, 1, 0 if quality & 8 else 1, 3, seed)
                d["rows"][S.FIXED_ROWS] = (0, 0)
                d["arows"][:] = [(0, -1), (1, -1)]
                games.append(dict(finished=quality, winner=int(bool(quality & 1)), turns=3, stats=[0] * 8,
                                  seed=seed, first=1, decisions=[d]))
        path = self.root / "mixed.ls5"
        write_samples(path, VOCAB, "quality regression", games, run={"games_unfinished": 4, "games_crashed": 2})
        return path

    def test_search_audit_survives_binary_and_cache(self):
        flags = readback.QUALITY_SEARCH_AUDITED | readback.QUALITY_SEARCH_FAULT | readback.QUALITY_SEARCH_OVERFLOW
        d = decision(1, 3, 1, 0, 3, 1)
        path = self.root / "fault.ls5"
        write_samples(path, VOCAB, "fault", [dict(finished=flags | 3, winner=1, turns=3,
                      stats=[0] * 8, seed=1, first=1, decisions=[d])])
        for samples in (S.decode(path), S.cached([path], None, self.root / "cache")):
            self.assertEqual(int(samples.quality[0]), flags | 2)
            _, _, admitted, report = B.sample_partition(samples, np.zeros(1, dtype=bool), strict=True)
            self.assertFalse(admitted[0])
            self.assertEqual(report["rejected"]["records"], 1)
            for reason in ("search_fault", "search_overflow"):
                self.assertEqual(report["reasons"][reason]["records"], 1)

    def test_quality_reasons_and_legacy_default(self):
        path = self.samples()
        s = S.decode(path)
        cache = S.cached([path], None, self.root / "cache")
        np.testing.assert_array_equal(s.quality, cache.quality)
        np.testing.assert_array_equal(s.finished, [1, 0, 0, 1, 1, 1, 1] * 2)
        self.assertEqual(readback.readback(path).mismatches, [])
        hold = B.holdout_mask(s.seed, 2, 1, rule="hash")
        train, held, admitted, report = B.sample_partition(s, hold, strict=True)
        np.testing.assert_array_equal(train, [0])
        np.testing.assert_array_equal(held, [7])
        np.testing.assert_array_equal(np.flatnonzero(admitted), [0, 7])
        self.assertEqual(report["rejected"], {"records": 12, "decisions": 12})
        self.assertEqual(report["reasons"], {
            "crashed": {"records": 2, "decisions": 2},
            "unfinished": {"records": 2, "decisions": 2},
            "blank_played": {"records": 4, "decisions": 4},
            "replay_unaligned": {"records": 4, "decisions": 4},
            "search_fallback": {"records": 0, "decisions": 0},
            **{reason: {"records": 0, "decisions": 0} for reason in
               ("search_unaudited", "search_refused", "search_fault", "search_overflow", "search_vocab_missing",
                "search_padding", "search_illegal", "missing_root")},
            "legacy_unknown": {"records": 2, "decisions": 2},
        })
        # 逐决定的拒答分账：这批夹具的质量块全 0
        self.assertEqual((report["decisions_refused"], report["decisions_partial"]), (0, 0))
        train, held, _, report = B.sample_partition(s, hold)
        np.testing.assert_array_equal(train, np.arange(7))
        np.testing.assert_array_equal(held, np.arange(7, 14))
        self.assertIsNone(report)
        np.testing.assert_array_equal(B.unfinished_weights(s, 0.25),
                                      [1, 0.25, 0.25, 1, 1, 1, 1] * 2)

    def test_the_new_game_bits_are_rejected_by_strict_admission_and_refused_decisions_carry_no_root_value(self):
        """格式 5 的三个新局位（① 词表外、③ 填充、④ 非法值）在严格准入下各拒一局，连同原有的 ② 拒答位；
        逐决定的拒答分账按质量块数；拒答过的决定 search_value() 是 NaN，建目标时不带根值。"""
        audited = readback.QUALITY_KNOWN | readback.QUALITY_SEARCH_AUDITED
        # (局位, 质量块)：① 8 次全回传、两行词表外；② 10 次尝试 2 次停在拒答叶；③ 死路 1 次；④ 作废 1 次——都守恒
        cases = [
            (readback.QUALITY_SEARCH_VOCAB_MISSING, (S.Q_VOCAB_MISSING, 8, 8, 0, 0, 0, 0, 2), [5, 3]),
            (readback.QUALITY_SEARCH_REFUSED, (S.Q_REFUSED_LEAF, 10, 8, 2, 0, 0, 0, 0), [5, 3]),
            (readback.QUALITY_SEARCH_PADDING, (S.Q_DEAD_END | S.Q_TRUNCATED, 8, 7, 0, 0, 0, 1, 0), [4, 3]),
            (readback.QUALITY_SEARCH_ILLEGAL, (S.Q_ILLEGAL, 8, 7, 0, 1, 0, 0, 0), [4, 3]),
        ]
        games = []
        for i, (bit, q, visits) in enumerate(cases):
            d = decision(1, 3, 1, -2, 3, i + 1, visits=visits)
            d["value"], d["q"] = 0.5, q
            games.append(dict(finished=audited | bit | 1, winner=1, turns=3, stats=[0] * 8, seed=i + 1, first=1, decisions=[d]))
        clean = decision(1, 3, 1, -2, 3, 9, visits=[2, 1])
        clean["value"], clean["q"] = 0.5, (0, 3, 3, 0, 0, 0, 0, 0)
        games.append(dict(finished=audited | 1, winner=1, turns=3, stats=[0] * 8, seed=9, first=1, decisions=[clean]))
        path = self.root / "quality5.ls5"
        write_samples(path, VOCAB, "quality5", games)
        self.assertEqual(readback.readback(path).mismatches, [])
        s = S.decode(path)
        np.testing.assert_array_equal(s.refused(), [True, True, True, True, False])
        np.testing.assert_array_equal(s.search_value(), [np.nan, np.nan, np.nan, np.nan, 0.5])
        _, _, admitted, report = B.sample_partition(s, np.zeros(s.games, dtype=bool), strict=True)
        np.testing.assert_array_equal(admitted, [False, False, False, False, True])
        for reason in ("search_vocab_missing", "search_refused", "search_padding", "search_illegal"):
            self.assertEqual(report["reasons"][reason], {"records": 1, "decisions": 1})
        self.assertEqual(report["rejected"], {"records": 4, "decisions": 4})
        self.assertEqual((report["decisions_refused"], report["decisions_partial"]), (1, 3))
        B.targets(s)                                                   # 拒答决定的根值已是 NaN：建目标不报错
        s.q_flags[1] = 0                                               # 带扣：有拒答叶却带着有限根值，拒收
        with self.assertRaisesRegex(ValueError, "refused leaves carries a search root value"):
            B.targets(s)

    def test_rejected_rows_do_not_change_policy_value_or_holdout(self):
        s = S.decode(self.samples())
        hold = B.holdout_mask(s.seed, 2, 1, rule="hash")
        train, held, _, _ = B.sample_partition(s, hold, strict=True)
        default_train, default_held, _, _ = B.sample_partition(s, hold)
        kinds = s.row_kinds()
        # 固定预测对正常局答对、价值估 0.75，污样本的策略或价值分数不同。
        class Predictor(torch.nn.Module):
            output_names = ("logits", "value")

            def forward(self, **inputs):
                count = len(inputs["card"])
                return torch.tensor([[0., 2.]]).repeat(count, 1), torch.full((count,), 0.75)

        model = Predictor().eval()
        weights = {"policy": 1.0, "value": 1.0}

        def losses(idx):
            return B.loss_of(model, B.Batch(s, kinds, idx, CPU, targets), weights)[1]

        # 第一局的胜者为 1。把被拒局的结果改成输，以证明默认价值分数确会纳入它们。
        s.winner[[3, 4, 6, 10, 11, 13]] = 2
        targets = B.targets(s)
        strict = losses(train)
        self.assertEqual(strict, losses([0]))
        self.assertAlmostEqual(strict["policy"], float(np.log1p(np.exp(-2))), places=5)
        self.assertAlmostEqual(strict["value"], float(-np.log(0.75)), places=5)
        self.assertGreater(losses(default_train)["policy"], strict["policy"])
        self.assertGreater(losses(default_train)["value"], strict["value"])

        class DistributionPredictor(Predictor):
            def forward(self, **inputs):
                policy, value = super().forward(**inputs)
                logits = torch.tensor([[0.] * 16 + [2.]]).repeat(len(policy), 1)
                return policy, value, logits

        distribution = DistributionPredictor().eval()
        self.assertAlmostEqual(B.loss_of(distribution, B.Batch(s, kinds, train, CPU, targets), weights)[1]["value"],
                               float(np.log1p(16 * np.exp(-2))), places=5)
        self.assertGreater(B.loss_of(distribution, B.Batch(s, kinds, default_train, CPU, targets), weights)[1]["value"],
                           float(np.log1p(16 * np.exp(-2))))
        score = B.score(model, s, kinds, held, CPU, t=targets)
        self.assertEqual(score["agreement"], 1.0)
        self.assertAlmostEqual(score["brier"], 0.0625)
        default = B.score(model, s, kinds, default_held, CPU, t=targets)
        self.assertLess(default["agreement"], score["agreement"])
        self.assertGreater(default["brier"], score["brier"])

        # 被拒样本的根访问数也不能改变严格训练的关键度归一化。
        s.visits[3] = np.array([4, 0])
        self.assertEqual(float(B.criticality_weights(s, 2.0, idx=train)[0]), 1.0)
        self.assertLess(float(B.criticality_weights(s, 2.0)[0]), 1.0)

        # evaluate 从严格 checkpoint 继承同一口径，用真实评估表，推理模型用固定值。
        output = self.root / "table.json"
        args = ["evaluate", "--models", "audit.pt", "--samples",
                str(self.root), "--device", "cpu", "--out", str(output)]
        checkpoint = {"split": {"rule": "hash", "mod": 2, "below": 1}, "fit": {"admission": {"mode": "strict"}}}
        with patch.object(C, "read_checkpoint", return_value=checkpoint), patch.object(
                C, "load_model", return_value=small_model()), patch.object(
                C.S, "load", return_value=s), contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(C.main(args), 0)
        report = json.loads(output.read_text())
        self.assertEqual(report["held out"]["records"], 1)
        self.assertEqual(report["held out"]["decisions"], 1)
        self.assertEqual(report["held out"]["train records"], 1)
        self.assertEqual(report["admission"]["rejected"]["records"], 12)
