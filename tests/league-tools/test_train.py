"""训练器(tools/league/train)：样本文件读回来是不是写出去的那样、一批决定怎么摆、损失、导出的 ONNX 和对拍。
torch 和 onnxruntime 只在训练用的虚拟环境里，系统 Python 没有它们：没有就整组跳过。"""
import json
import math
import struct
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league.train import vc_runtime  # noqa: E402,F401   必须在 numpy、torch 之前：见那个文件的说明
from league_case import LeagueCase  # noqa: E402

import numpy as np  # noqa: E402

try:
    import torch
except ImportError:
    torch = None

if torch is None:
    onnx = onnxruntime = None
else:
    try:
        import onnx
        import onnxruntime
    except ImportError:
        onnx = onnxruntime = None

if torch is not None:
    from league.train import samples as S
    from league.train import train as T
    from league.train import winloss as W
    from league.train.model import OUTPUTS, Net, export

MISSING = "torch and onnxruntime are not in this Python (the training venv has them)"
NO_RUNTIME = "onnx and onnxruntime are not both in this Python (the training venv has them): the ONNX export needs onnx"
VOCAB = [f"CARD_{i:02d}" for i in range(20)]


ARCH = dict(names=["Arch A", "Arch B", "Arch C"], classes=["Warlock", "Warlock", "Mage"], shares=[5000, 3000, 2000])


def write_samples(path, vocab, tag, games, arch=None):
    """照 solostone-samples/2 写一份小文件。arch 是原型词表（names/classes/shares，不给了空表）。
    每一局：winner、finished、turns、stats、decisions、mine_arch、their_arch；
    一个决定接一个决定：头（各段几行）、这个决定全部行的卡、全部行的第二张卡、全部行的原型、全部行的 16 个数；
    答案是 -2 的决定尾巴上还有访问次数。"""
    out = bytearray(S.MAGIC)
    out += struct.pack("<ii", S.WIDTH, len(vocab))
    for name in vocab:
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
    arch = arch or dict(names=[], classes=[], shares=[])
    out += struct.pack("<i", len(arch["names"]))
    for name, card_class, share in zip(arch["names"], arch["classes"], arch["shares"]):
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
        raw = card_class.encode("utf-8")
        out += bytes([len(raw)]) + raw
        out += struct.pack("<i", share)
    raw = tag.encode("utf-8")
    out += bytes([len(raw)]) + raw
    for number, game in enumerate(games):
        out += struct.pack("<iiiii", number, game["finished"], game["winner"], game["turns"], len(game["decisions"]))
        out += struct.pack("<ii", game.get("mine_arch", -1), game.get("their_arch", -1))
        out += struct.pack("<8i", *game["stats"])
        out += struct.pack("<i", len(game["decisions"]))
        for index, d in enumerate(game["decisions"]):
            hand, mine, theirs, counts, actions = (d[key] for key in ("hand", "mine", "theirs", "counts", "actions"))
            assert len(d["rows"]) == S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts + actions
            out += struct.pack("<iiiiiifiiiii", index, d["seat"], d["turn"], d["kind"], d["label"], d["phase"], d["value"], hand, mine, theirs, counts, actions)
            for card, _ in d["rows"]:
                out += struct.pack("<i", card)
            for _, second in d["rows"]:
                out += struct.pack("<i", second)
            for deck in d.get("decks", [-1] * len(d["rows"])):
                out += struct.pack("<i", deck)
            for numbers in d["num"]:
                out += struct.pack(f"<{S.WIDTH}h", *numbers)
            if d["label"] == -2:
                visits = d["visits"]
                out += struct.pack("<i", len(visits)) + struct.pack(f"<{len(visits)}i", *visits)
    path.write_bytes(out)


def decision(seat, turn, kind, label, phase, seed, hand=3, mine=1, theirs=2, counts=4, actions=2, visits=None):
    """一个决定，它的行是定出来的随机数。rows 是 (卡, 第二张卡)，num 是每行 16 个数，decks 每行一个原型序号。"""
    n = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts + actions
    rng = np.random.default_rng(seed)
    cards = rng.integers(-1, len(VOCAB), (n, 2))
    decks = [-1 if row < 7 or row >= 10 else row - 7 for row in range(n)]   # 候选三行是原型 0、1、2，其余 -1
    return dict(seat=seat, turn=turn, kind=kind, label=label, phase=phase, value=float("nan"), hand=hand, mine=mine, theirs=theirs, counts=counts,
                actions=actions, visits=visits, decks=decks, rows=[(int(a), int(b)) for a, b in cards],
                num=rng.integers(-2, 16000, (n, S.WIDTH)).tolist())


def two_games():
    first = dict(winner=1, finished=1, turns=12, mine_arch=0, their_arch=2, stats=[2, 1, 1, 1, 8, 3, 0, 0], decisions=[
        decision(1, 0, 0, 0b101, 1, seed=1, hand=3, mine=0, theirs=0, counts=0, actions=0),
        decision(1, 5, 1, 0, 3, seed=2),
        decision(2, 6, 1, 1, 2, seed=3),
    ])
    second = dict(winner=0, finished=0, turns=30, mine_arch=0, their_arch=2, stats=[0] * 8, decisions=[decision(2, 9, 1, -1, 2, seed=4)])
    return [first, second]


def synthetic(decisions=300, seed=0):
    """直接拼一个 Samples：每个决定 15 行（10 行固定、1 行手牌、1 行激活、3 个动作），每 4 个里第 1 个是换牌。
    答案是定出来的：普通决定留第「局号 % 3」个动作，换牌在手牌那张卡的序号是偶数时留下它，偶数局赢、奇数局输。
    候选三行的原型序号是局号转着来，其余行是 -1。"""
    rng = np.random.default_rng(seed)
    games = np.arange(decisions) % 10
    card = rng.integers(-1, len(VOCAB), (decisions, 15)).astype(np.int16)
    card[:, 0] = games
    card[:, 10] = np.arange(decisions) % len(VOCAB)
    deck = np.full((decisions, 15), -1, dtype=np.int16)
    deck[:, 7:10] = (games[:, None] + np.arange(3)[None, :]) % len(ARCH["names"])
    kind = (np.arange(decisions) % 4 != 0).astype(np.int8)          # 1 是普通决定，0 是换牌
    label = np.where(kind == 0, np.arange(decisions) % 2 == 0, games % 3).astype(np.int32)
    return S.Samples(
        vocab=list(VOCAB), tag="made up", card=card.reshape(-1), card2=rng.integers(-1, len(VOCAB), decisions * 15).astype(np.int16),
        deck=deck.reshape(-1), num=rng.integers(-2, 16000, (decisions * 15, S.WIDTH)).astype(np.int16),
        start=np.arange(decisions + 1, dtype=np.int64) * 15,
        hand=np.ones(decisions, dtype=np.int16), mine=np.zeros(decisions, dtype=np.int16), theirs=np.zeros(decisions, dtype=np.int16),
        counts=np.zeros(decisions, dtype=np.int16), actions=np.where(kind == 0, 0, 3).astype(np.int16),
        label=label, phase=np.where(kind == 0, 1, 2).astype(np.int8), kind=kind, seat=np.ones(decisions, dtype=np.int8),
        turn=np.full(decisions, 5, dtype=np.int16), value=np.full(decisions, np.nan, dtype=np.float32),
        visits=np.full(decisions, None, dtype=object), game=games.astype(np.int32),
        source=np.zeros(10, dtype=np.int16), winner=np.where(np.arange(10) % 2 == 0, 1, 2).astype(np.int8), finished=np.ones(10, dtype=np.int8),
        turns=np.full(10, 20, dtype=np.int16), mine_arch=(games % 3).astype(np.int16), their_arch=np.full(10, 2, dtype=np.int16),
        stats=np.zeros((10, 8), dtype=np.int32),
        arch_names=list(ARCH["names"]), arch_classes=list(ARCH["classes"]), arch_shares=list(ARCH["shares"]),
    )


@unittest.skipIf(torch is None, MISSING)
class SampleFiles(LeagueCase):
    def test_reads_back_what_the_layout_holds(self):
        games = two_games()
        write_samples(self.tmp_path / "a.ls2", VOCAB, "shard0", games, ARCH)
        s = S.load([self.tmp_path / "a.ls2"])
        self.assertEqual(s.decisions, 4)
        self.assertEqual(list(s.lengths()), [14, 23, 23, 23])
        self.assertEqual(list(s.seat), [1, 1, 2, 2])
        self.assertEqual(list(s.game), [0, 0, 0, 1])
        self.assertEqual(list(s.source), [0, 0])
        self.assertEqual(list(s.winner), [1, 0])
        self.assertEqual(list(s.kind), [0, 1, 1, 1])
        self.assertEqual(list(s.label), [0b101, 0, 1, -1])
        self.assertEqual(list(s.phase), [1, 3, 2, 2])
        self.assertEqual(s.vocab, VOCAB)
        self.assertEqual(s.arch_names, ARCH["names"])
        self.assertEqual(s.arch_classes, ARCH["classes"])
        self.assertEqual(s.arch_shares, ARCH["shares"])
        self.assertEqual(list(s.mine_arch), [0, 0])
        self.assertEqual(list(s.their_arch), [2, 2])
        self.assertIn("a.ls2:shard0", s.tag)
        rows = games[0]["decisions"][1]["rows"]
        self.assertEqual(s.card[14:37].tolist(), [card for card, _ in rows])
        self.assertEqual(s.card2[14:37].tolist(), [second for _, second in rows])
        self.assertEqual(s.deck[14:37].tolist(), games[0]["decisions"][1]["decks"])
        self.assertEqual(s.num[14:37, 3].tolist(), [numbers[3] for numbers in games[0]["decisions"][1]["num"]])
        self.assertEqual(s.stats[0].tolist(), games[0]["stats"])
        # 前 7 行依次 0 到 6，候选三行 12，手牌 7，我的随从 8，对方的 9，激活计数 13，计数 10，动作 11。
        self.assertEqual(s.row_kinds()[:37].tolist(),
                         [0, 1, 2, 3, 4, 5, 6, 12, 12, 12, 7, 7, 7, 13]
                         + [0, 1, 2, 3, 4, 5, 6, 12, 12, 12] + [7] * 3 + [8] + [9] * 2 + [13] + [10] * 4 + [11] * 2)
        self.assertEqual(list(s.action_start()), [14, 21, 21, 21])

    def test_games_are_numbered_on_across_files_and_say_which_file(self):
        games = two_games()
        write_samples(self.tmp_path / "a.ls2", VOCAB, "shard0", games)
        write_samples(self.tmp_path / "b.ls2", VOCAB, "shard1", [games[0]])
        s = S.load([self.tmp_path / "a.ls2", self.tmp_path / "b.ls2"])
        self.assertEqual(list(s.game), [0, 0, 0, 1, 2, 2, 2])
        self.assertEqual(list(s.source), [0, 0, 1])
        self.assertEqual(list(s.winner), [1, 0, 1])

    def test_owner_files_are_named_by_their_tag(self):
        """tag 带 owner-replay 的文件（负责人真实对局转出来的样本）按 load 顺序认出序号，决定按它的局选出来。"""
        write_samples(self.tmp_path / "a.ls2", VOCAB, "owner-replay-s1-2", [two_games()[0]])
        write_samples(self.tmp_path / "b.ls2", VOCAB, "shard0", [two_games()[1]])
        s = S.load([self.tmp_path / "a.ls2", self.tmp_path / "b.ls2"])
        self.assertEqual(T.owner_sources(s.tag), [0])
        owner = np.isin(s.source[s.game], T.owner_sources(s.tag))
        self.assertEqual(int(owner.sum()), 3)          # a.ls2 一个文件，它的三个决定
        self.assertEqual(list(owner), [True, True, True, False])

    def test_who_won_is_judged_per_seat(self):
        write_samples(self.tmp_path / "a.ls2", VOCAB, "shard0", two_games())
        s = S.load([self.tmp_path / "a.ls2"])
        outcome = s.outcome()
        self.assertEqual(outcome[:3].tolist(), [1.0, 1.0, 0.0])
        self.assertTrue(np.isnan(outcome[3]))

    def test_a_file_that_ends_elsewhere_is_refused(self):
        write_samples(self.tmp_path / "a.ls2", VOCAB, "shard0", two_games())
        path = self.tmp_path / "a.ls2"
        path.write_bytes(path.read_bytes()[:-3])
        with self.assertRaisesRegex(ValueError, "layout"):
            S.load([path])

    def test_the_vocabulary_must_be_the_same_in_every_file(self):
        write_samples(self.tmp_path / "a.ls2", VOCAB, "shard0", two_games())
        write_samples(self.tmp_path / "b.ls2", VOCAB[:-1], "shard1", two_games())
        with self.assertRaisesRegex(ValueError, "vocabulary"):
            S.load([self.tmp_path / "a.ls2", self.tmp_path / "b.ls2"])

    def test_the_two_answer_forms_carry_the_same_decision(self):
        """同一个决定写两遍：一遍答案记下标（第 0 轮的写法），一遍记访问次数（自博弈的写法，-2）。
        读回来的局面三列一字不差，答案各归各的列。"""
        plain = decision(1, 5, 1, 2, 3, seed=7)
        counted = decision(1, 5, 1, -2, 3, seed=7, visits=[5, 12])
        assert plain["rows"] == counted["rows"] and plain["num"] == counted["num"] and plain["decks"] == counted["decks"]
        games = [dict(winner=1, finished=1, turns=12, stats=[0] * 8, decisions=[plain, counted])]
        write_samples(self.tmp_path / "a.ls2", VOCAB, "shard0", games)
        s = S.load([self.tmp_path / "a.ls2"])
        self.assertEqual(list(s.label), [2, -2])
        self.assertIsNone(s.visits[0])
        self.assertEqual(s.visits[1].tolist(), [5, 12])
        lengths = s.lengths()
        self.assertEqual(list(lengths), [23, 23])
        a, b = int(s.start[0]), int(s.start[1])
        self.assertTrue((s.card[a:a + 23] == s.card[b:b + 23]).all())
        self.assertTrue((s.card2[a:a + 23] == s.card2[b:b + 23]).all())
        self.assertTrue((s.deck[a:a + 23] == s.deck[b:b + 23]).all())
        self.assertTrue((s.num[a:a + 23] == s.num[b:b + 23]).all())
        kinds = s.row_kinds()[b:b + 23].tolist()
        self.assertEqual(kinds, [0, 1, 2, 3, 4, 5, 6, 12, 12, 12, 7, 7, 7, 8, 9, 9, 13, 10, 10, 10, 10, 11, 11])

    def test_only_the_seats_asked_for(self):
        write_samples(self.tmp_path / "a.ls2", VOCAB, "shard0", two_games())
        s = S.load([self.tmp_path / "a.ls2"], seats=[2])
        self.assertEqual(list(s.seat), [2, 2])
        self.assertEqual(list(s.lengths()), [23, 23])
        rows = two_games()[0]["decisions"][2]["rows"]                   # 两个数组按同样的决定切
        self.assertEqual(s.card[0:23].tolist(), [card for card, _ in rows])
        self.assertEqual(s.card2[0:23].tolist(), [second for _, second in rows])
        self.assertEqual(s.game.tolist(), [0, 1])


@unittest.skipIf(torch is None, MISSING)
class Batches(LeagueCase):
    def test_pads_marks_the_action_rows_and_reaches_the_device(self):
        s = synthetic(9)
        batch = T.Batch(s, s.row_kinds(), np.array([4, 1]), torch.device("cpu"))
        self.assertEqual(tuple(batch.tensors["card"].shape), (2, T.ROWS))
        self.assertEqual(batch.tensors["card"][1, 15:].tolist(), [-1] * (T.ROWS - 15))     # 补的空行
        self.assertEqual(batch.tensors["valid"][1].sum().item(), 15)
        self.assertEqual(batch.tensors["is_action"][1].nonzero().flatten().tolist(), [12, 13, 14])
        self.assertEqual(batch.tensors["kind"][1, :15].tolist(), [0, 1, 2, 3, 4, 5, 6, 12, 12, 12, 7, 13, 11, 11, 11])
        # 候选三行带着原型序号（决定 4 的局号是 4：(4..6)%3 = 1,2,0），其余行是 -1
        self.assertEqual(batch.tensors["deck"][1, :15].tolist(), [-1] * 7 + [1, 2, 0] + [-1] * 5)
        self.assertEqual(batch.start.tolist(), [12, 12])
        self.assertEqual(batch.label.tolist(), s.label[[4, 1]].tolist())
        self.assertEqual(batch.tensors["num"][1, 15:].abs().sum().item(), 0)
        self.assertTrue(batch.has_outcome.all())

    def test_a_candidate_row_without_an_archetype_is_masked_out(self):
        s = synthetic(4)
        for offset in (7, 8, 9):                          # 候选行没有原型：valid 是 0，网络不读
            s.deck[offset::15] = -1
        batch = T.Batch(s, s.row_kinds(), np.array([0]), torch.device("cpu"))
        self.assertEqual(batch.tensors["valid"][0, 7:10].tolist(), [0.0, 0.0, 0.0])
        self.assertEqual(batch.tensors["valid"][0].sum().item(), 12.0)
        for offset in (7, 8, 9):                          # 有原型了：恢复成 1
            s.deck[offset::15] = 1
        batch = T.Batch(s, s.row_kinds(), np.array([0]), torch.device("cpu"))
        self.assertEqual(batch.tensors["valid"][0, 7:10].tolist(), [1.0, 1.0, 1.0])

    def test_usable_drops_what_does_not_fit_and_what_has_no_action(self):
        s = synthetic(8)
        self.assertEqual(len(T.usable(s)), 8)                       # 换牌没有动作行，也进
        s.start = np.concatenate([[0], np.cumsum([15, 200, 15, 15, 15, 15, 15, 15])]).astype(np.int64)
        self.assertEqual(T.usable(s).tolist(), [0, 2, 3, 4, 5, 6, 7])
        s.actions[:] = 0
        s.kind[:] = 1
        self.assertEqual(T.usable(s).tolist(), [])

    def test_line_stats_are_one_seats_and_say_who_won(self):
        write_samples(self.tmp_path / "a.ls2", VOCAB, "shard0", two_games())
        s = S.load([self.tmp_path / "a.ls2"])
        self.assertEqual(T.seat_games(s, 1).tolist(), [0])                  # 第二局只有二号位做过决定
        self.assertEqual(T.seat_games(s, 2).tolist(), [0, 1])
        first = T.line_stats(s, np.array([0]), 1)
        self.assertEqual((first["games"], first["finished"], first["won"]), (1, 1, 1.0))
        self.assertEqual((first["BE_017 on the board"], first["saw the sword"], first["activations per game"]), (1.0, 1.0, 2.0))
        self.assertEqual(T.line_stats(s, np.array([0]), 2)["won"], 0.0)
        self.assertTrue(math.isnan(T.line_stats(s, np.array([1]), 1)["won"]))     # 没打完的不算
        self.assertEqual(T.line_stats(s, np.array([], dtype=np.int64), 1), {"games": 0})
        self.assertIsNone(T.line_stats(s, np.array([0]), 1)["fell back to greedy"])     # 老师不报胜率，就不量
        s.value[1] = 0.5                                                    # 一号位这一局两个决定里一个没报：退回了贪心
        self.assertAlmostEqual(T.line_stats(s, np.array([0]), 1)["fell back to greedy"], 0.5)

    def test_the_model_is_shown_only_the_cards_of_the_decisions_it_learns_from(self):
        s = synthetic(4)
        s.card[:] = -1
        s.card2[:] = -1
        s.card[0:15] = 3
        s.card2[15:30] = 4
        s.card[30:45] = 5
        s.card[45:60] = 6
        shown = T.training_cards(s, np.array([0, 1]))
        self.assertEqual(sorted(set(shown.tolist())), [-1, 3, 4])
        self.assertEqual(sorted(set(T.training_cards(s, np.array([2, 3])).tolist())), [-1, 5, 6])

    def test_weights_are_read_per_phase_and_the_rest_stay(self):
        self.assertEqual(T.weights("3=2,6=3"), {1: 1.0, 2: 1.0, 3: 2.0, 4: 2.0, 5: 2.0, 6: 3.0})
        self.assertEqual(T.weights(""), T.DEFAULT_WEIGHTS)


@unittest.skipIf(torch is None, MISSING)
class Learning(LeagueCase):
    def test_the_three_heads_learn_a_made_up_rule(self):
        torch.manual_seed(1)
        s = synthetic(160)
        model = Net(len(VOCAB), dim=32, heads=2, layers=2, decks=len(ARCH))   # 合成数据的原型词表和 ARCH 一样大
        optimiser = torch.optim.AdamW(model.parameters(), lr=2e-3)
        weights = torch.ones(8)
        kinds = s.row_kinds()
        for _ in range(60):
            for batch in T.iterate(s, kinds, np.arange(s.decisions), 64, torch.device("cpu")):
                loss, _ = T.loss_of(model, batch, weights)
                optimiser.zero_grad()
                loss.backward()
                optimiser.step()
        result = T.score(model, s, kinds, np.arange(s.decisions), torch.device("cpu"))
        self.assertGreater(result["agreement"], 0.9, result)
        self.assertGreater(result["mulligan"]["exact"], 0.9, result)
        self.assertLess(result["brier"], 0.15, result)
        self.assertEqual(result["decisions"], int((s.kind == 1).sum()))

    def test_the_answer_counts_from_the_action_rows_not_from_the_first_row(self):
        s = synthetic(4)
        s.kind[:] = 1
        s.phase[:] = 2
        s.label[:] = 0
        s.actions[:] = 3
        batch = T.Batch(s, s.row_kinds(), np.array([0]), torch.device("cpu"))
        model = Net(len(VOCAB), dim=16, heads=2, layers=1, decks=len(ARCH))
        with torch.no_grad():
            for parameter in model.parameters():
                parameter.zero_()
            model.policy.bias.fill_(1.0)                      # 每个动作行同分：取到的是动作段的第一行，第 12 行
            picked = model(**batch.tensors)[0].argmax(1) - batch.start
        self.assertEqual(picked.tolist(), [0])


@unittest.skipIf(torch is None, MISSING)
class WinAndLoss(LeagueCase):
    """怎么赢的、怎么输的（winloss.py）：出过剑、恩佐斯上过场、恩佐斯弃掉了，各是每局统计里的第 3、4、7 个。"""

    @staticmethod
    def stats(sword=0, board=0, discarded=1):
        return [0, 0, sword, board, 0, 0, discarded, 0]

    def test_a_game_is_named_from_its_three_facts(self):
        self.assertEqual(W.classify(self.stats(sword=1), True), W.WON_SWORD)
        self.assertEqual(W.classify(self.stats(board=1), True), W.WON_BOARD)
        self.assertEqual(W.classify(self.stats(), True), W.WON_EARLY)
        self.assertEqual(W.classify(self.stats(discarded=0), False), W.LOST_EARLY)
        self.assertEqual(W.classify(self.stats(), False), W.LOST_SETUP)
        self.assertEqual(W.classify(self.stats(board=1), False), W.LOST_BOARD)
        self.assertEqual(W.classify(self.stats(sword=1, board=1), False), W.LOST_SWORD)

    def test_each_shard_table_is_joined_with_its_sample_files_by_seat(self):
        header = "key1\tkey2\tdeck1\tdeck2\tarchetype1\tarchetype2\tseed\tfirst\twinner\ttied\tfinished\n"
        rows = ["kb\tk1\tdb69f7397791\ta1b2c3d4e5f6\tBoarlock\tShadow Priest\t1\t1\t1\t0\t1\n",
                "kb\tk1\tdb69f7397791\ta1b2c3d4e5f6\tBoarlock\tShadow Priest\t2\t2\t2\t0\t1\n",
                "k2\tkb\t32b40a812217\tdb69f7397791\tMiracle Druid\tBoarlock\t1\t1\t0\t0\t0\n"]
        (self.tmp_path / "t-0.tsv").write_text(header + "".join(rows), encoding="utf-8")
        mulligan = dict(hand=3, mine=0, theirs=0, counts=0, actions=0)
        won_by_sword = dict(winner=1, finished=1, turns=12, stats=[6, 2, 1, 1, 8, 10, 1, 0], decisions=[decision(1, 0, 0, 3, 1, seed=1, **mulligan)])
        lost_early = dict(winner=2, finished=1, turns=9, stats=[0] * 8, decisions=[decision(1, 0, 0, 3, 1, seed=2, **mulligan)])
        unfinished = dict(winner=0, finished=0, turns=30, stats=[0] * 8, decisions=[decision(2, 0, 0, 3, 1, seed=3, **mulligan)])
        write_samples(self.tmp_path / "shard0of6-7-seat1.ls2", VOCAB, "shard0of6-7", [won_by_sword, lost_early])
        write_samples(self.tmp_path / "shard0of6-7-seat2.ls2", VOCAB, "shard0of6-7", [unfinished])
        table = W.table(self.tmp_path, 7)
        self.assertEqual([line[0] for line in table], ["Shadow Priest", "Miracle Druid", "ALL"])
        priest = dict(zip(["games", "won", *W.KINDS], table[0][1:]))
        self.assertEqual((priest["games"], priest["won"]), (2, 0.5))
        self.assertEqual((priest[W.WON_SWORD], priest[W.LOST_EARLY]), (0.5, 0.5))      # 一局靠剑赢了，一局恩佐斯没弃掉就输了
        druid = dict(zip(["games", "won", *W.KINDS], table[1][1:]))
        self.assertEqual((druid[W.UNFINISHED], druid["won"]), (1.0, 0.0))
        self.assertEqual(table[2][1], 3)
        # 表里多一行、样本里没有：次序对不上了就报错，不静默地少数。
        with (self.tmp_path / "t-0.tsv").open("a", encoding="utf-8") as handle:
            handle.write(rows[0])
        with self.assertRaisesRegex(ValueError, "same order"):
            W.table(self.tmp_path, 7)


@unittest.skipIf(onnx is None or onnxruntime is None, NO_RUNTIME)
class Export(LeagueCase):
    def test_the_onnx_file_agrees_with_torch(self):
        torch.manual_seed(2)
        model = Net(len(VOCAB), dim=16, heads=2, layers=2).eval()
        model.mark_seen(torch.tensor([0, 3, 7]))
        path = self.tmp_path / "tiny.onnx"
        export(model, path, 24)
        session = onnxruntime.InferenceSession(str(path), providers=["CPUExecutionProvider"])
        card = np.array([[0, 3, 7, 9, -1] + [-1] * 19], dtype=np.int64)
        card2 = np.array([[3, -1, -1, -1, -1] + [-1] * 19], dtype=np.int64)
        deck = np.full((1, 24), -1, dtype=np.int64)
        num = np.arange(24 * 16, dtype=np.float32).reshape(1, 24, 16) - 100
        kind = np.array([[0, 1, 7, 11, 11] + [0] * 19], dtype=np.int64)
        valid = np.array([[1] * 5 + [0] * 19], dtype=np.float32)
        action = np.array([[0, 0, 0, 1, 1] + [0] * 19], dtype=np.float32)
        arrays = dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid, is_action=action)
        with torch.no_grad():
            expected = [value.numpy() for value in model(**{key: torch.from_numpy(value) for key, value in arrays.items()})]
        got = session.run(list(OUTPUTS), arrays)
        for name, a, b in zip(OUTPUTS, expected, got):
            np.testing.assert_allclose(a, b, atol=1e-5, err_msg=name)
        self.assertEqual(int(got[3][0]), 1)                                  # 序号 9 没见过
        self.assertTrue((got[0][0, :3] < -1e8).all())                         # 不是动作的行
        self.assertTrue(np.isfinite(got[0][0, 3:5]).all())
        # 补的空行换成别的卡，结果不变。
        other = dict(arrays, card=card.copy(), card2=card2.copy())
        other["card"][0, 5:] = 0
        other["card2"][0, 5:] = 1
        padded = session.run(list(OUTPUTS), other)
        np.testing.assert_allclose(padded[0], got[0], atol=1e-5)
        self.assertEqual(int(padded[3][0]), 1)
        # 批的大小不定。
        bigger = session.run(list(OUTPUTS), {key: np.concatenate([value, value]) for key, value in arrays.items()})
        np.testing.assert_allclose(bigger[0][1], got[0][0], atol=1e-5)

    def test_parity_passes_on_its_own_dump_and_refuses_a_changed_one(self):
        torch.manual_seed(3)
        model = Net(len(VOCAB), dim=16, heads=2, layers=2, decks=1).eval()   # 这个局面没有原型行，词表给 1
        weights = self.tmp_path / "tiny.pt"
        torch.save({"state": model.state_dict(), "vocab": len(VOCAB), "dim": 16, "heads": 2, "layers": 2, "decks": 1}, weights)
        export(model, self.tmp_path / "tiny.onnx", T.ROWS)
        rng = np.random.default_rng(4)
        lines = []
        with torch.no_grad():
            for n_hand, n_actions in ((3, 2), (4, 0), (0, 5)):
                rows = S.FIXED_ROWS + S.ACTIVATION_ROWS + n_hand + n_actions
                card, card2 = rng.integers(-1, len(VOCAB), (1, T.ROWS)), rng.integers(-1, len(VOCAB), (1, T.ROWS))
                deck = np.full((1, T.ROWS), -1, dtype=np.int64)
                num = rng.integers(-2, 16000, (1, T.ROWS, S.WIDTH)).astype(np.float32)
                kind = np.zeros((1, T.ROWS), dtype=np.int64)
                kind[0, :rows] = S.row_kinds(np.arange(rows), n_hand, 0, 0, 0)
                valid, action = np.zeros((1, T.ROWS), dtype=np.float32), np.zeros((1, T.ROWS), dtype=np.float32)
                valid[0, :rows] = 1
                head = valid[0, :rows]
                head[(kind[0, :rows] == S.CANDIDATE_KIND) & (deck[0, :rows] < 0)] = 0   # 候选行没有原型不进网络
                action[0, rows - n_actions:rows] = 1
                card[0, rows:], card2[0, rows:] = -1, -1
                num[0, rows:] = 0                              # 补的空行照模拟器的摆法
                arrays = dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid, is_action=action)
                logits, value, keep, _ = model(**{key: torch.from_numpy(value) for key, value in arrays.items()})
                start = rows - n_actions
                lines.append(json.dumps(dict(Card=card[0, :rows].tolist(), Card2=card2[0, :rows].tolist(), Deck=deck[0, :rows].tolist(),
                                             Num=num[0, :rows].astype(int).tolist(),
                                             Hand=n_hand, Mine=0, Theirs=0, Counts=0, Actions=n_actions,
                                             logits=np.round(logits.numpy()[0, start:rows], 6).tolist(),
                                             value=round(float(value), 6), keep=np.round(keep.numpy()[0], 6).tolist())))
        dump = self.tmp_path / "dump.jsonl"
        dump.write_text("dumped 3 decisions\n" + "\n".join(lines) + "\n", encoding="utf-8")
        self.assertEqual(T.main(["parity", "--model", str(weights), "--dump", str(dump)]), 0)
        changed = json.loads(lines[0])
        changed["logits"][0] += 0.01
        dump.write_text("\n".join([json.dumps(changed)] + lines[1:]), encoding="utf-8")
        self.assertEqual(T.main(["parity", "--model", str(weights), "--dump", str(dump)]), 1)


if __name__ == "__main__":
    unittest.main()
