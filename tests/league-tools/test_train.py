"""训练器(tools/league/train)：格式 4 的样本文件读回来是不是写出去的那样、一批决定怎么摆（状态行、动作块、卡组画像）、
损失、检查点按卡牌 ID 和原型名对齐、导出的 ONNX（词表在元数据里）和对拍。
torch 和 onnxruntime 只在训练用的虚拟环境里，系统 Python 没有它们：没有就整组跳过。"""
import inspect
import json
import math
import struct
import sys
import unittest
from contextlib import contextmanager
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
    from league.train.model import OUTPUTS, SIZES, Net, export

MISSING = "torch and onnxruntime are not in this Python (the training venv has them)"
NO_RUNTIME = "onnx and onnxruntime are not both in this Python (the training venv has them): the ONNX export needs onnx"
VOCAB = [f"CARD_{i:02d}" for i in range(20)]

ARCH = dict(names=["Arch A", "Arch B", "Arch C"], classes=["Warlock", "Warlock", "Mage"], shares=[5000, 3000, 2000],
            profiles=[[100 * i + j for j in range(S.PROFILE_LEN if torch is not None else 52)] for i in range(3)])

FIXED_KINDS_ROW = [0, 14, 15, 1, 2, 3, 4, 5, 6, 16] + [12] * 8        # 固定 18 行的种类，照 Observation.Kind 的摆法


def write_samples(path, vocab, tag, games, arch=None, run=None):
    """照 solostone-samples/4 写一份小文件。arch 是原型词表（names/classes/shares/profiles，不给了空表）；
    run 是文件尾，缺的数里 games_unfinished 数 finished == 0 的局、decisions 数全部局的决定数，其余全 0。
    每一局：winner、finished、turns、steps、mine_arch、their_arch、我的画像（52 个 short）、stats、seed、first、
    两个牌表号、终局痕迹、decisions；一个决定接一个决定：头（各段几行加往后模拟的局数）、状态行块（行数 int，
    行的四列）、动作块（行数 int，行的三列）；尾巴次序固定：答案是 -2 的决定先有访问次数，roll_k > 0 的决定
    再有四个 int（终结、威胁、崩了、没打完）。最后是文件尾。"""
    out = bytearray(S.MAGIC)
    out += struct.pack("<ii", S.WIDTH, len(vocab))
    for name in vocab:
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
    arch = arch or dict(names=[], classes=[], shares=[], profiles=[])
    out += struct.pack("<i", len(arch["names"]))
    for name, card_class, share, profile in zip(arch["names"], arch["classes"], arch["shares"],
                                                arch.get("profiles") or [[0] * S.PROFILE_LEN] * len(arch["names"])):
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
        raw = card_class.encode("utf-8")
        out += bytes([len(raw)]) + raw
        out += struct.pack("<i", share)
        out += struct.pack(f"<{S.PROFILE_LEN}h", *profile)
    raw = tag.encode("utf-8")
    out += bytes([len(raw)]) + raw
    for number, game in enumerate(games):
        out += struct.pack("<iiiii", number, game["finished"], game["winner"], game["turns"], len(game["decisions"]))
        out += struct.pack("<ii", game.get("mine_arch", -1), game.get("their_arch", -1))
        out += struct.pack(f"<{S.PROFILE_LEN}h", *game.get("mine_profile", [0] * S.PROFILE_LEN))
        out += struct.pack("<8i", *game["stats"])
        out += struct.pack("<ii", game.get("seed", 0), game.get("first", 0))
        for deck_id in (game.get("mine_deck", ""), game.get("their_deck", "")):
            raw = deck_id.encode("utf-8")
            out += bytes([len(raw)]) + raw              # 牌表号不到 128 字节：一个字节的长度加 UTF-8
        trace = game.get("trace", [])
        out += struct.pack("<i", len(trace))
        for card, copies in trace:
            out += struct.pack("<ii", card, copies)
        out += struct.pack("<i", len(game["decisions"]))
        for index, d in enumerate(game["decisions"]):
            hand, mine, theirs, counts, actions = (d[key] for key in ("hand", "mine", "theirs", "counts", "actions"))
            roll_k = d.get("roll_k", sum(d.get("roll", ())))
            assert len(d["rows"]) == S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
            assert len(d["arows"]) == actions
            out += struct.pack("<iiiiiifiiiiii", index, d["seat"], d["turn"], d["kind"], d["label"], d["phase"], d["value"],
                               hand, mine, theirs, counts, actions, roll_k)
            out += struct.pack("<i", len(d["rows"]))                 # 状态行块的行数
            for card, _ in d["rows"]:
                out += struct.pack("<i", card)
            for _, second in d["rows"]:
                out += struct.pack("<i", second)
            for deck in d.get("decks", [-1] * len(d["rows"])):
                out += struct.pack("<i", deck)
            for numbers in d["num"]:
                out += struct.pack(f"<{S.WIDTH}h", *numbers)
            out += struct.pack("<i", actions)                        # 动作块的行数
            for card, _ in d["arows"]:
                out += struct.pack("<i", card)
            for _, second in d["arows"]:
                out += struct.pack("<i", second)
            for numbers in d["anum"]:
                out += struct.pack(f"<{S.WIDTH}h", *numbers)
            if d["label"] == -2:
                visits = d["visits"]
                out += struct.pack("<i", len(visits)) + struct.pack(f"<{len(visits)}i", *visits)
            if roll_k > 0:
                out += struct.pack("<4i", *d["roll"])
    run = run or {}
    out += struct.pack("<8i", -1,
                       run.get("games_unfinished", sum(1 for game in games if game["finished"] == 0)),
                       run.get("games_crashed", 0),
                       len(games),
                       run.get("decisions", sum(len(game["decisions"]) for game in games)),
                       run.get("rollouts", 0), run.get("rollout_crashed", 0), run.get("rollout_unfinished", 0))
    out += struct.pack("<2q", run.get("game_ms", 0), run.get("label_ms", 0))
    path.write_bytes(out)


def decision(seat, turn, kind, label, phase, seed, hand=3, mine=1, theirs=2, counts=4, actions=2, visits=None, roll=None):
    """一个决定：状态行 n = 18 固定 + 1 激活 + 手牌 + 我的随从 + 对方的随从 + 计数，动作单独 actions 行。
    rows / arows 是 (卡, 第二张卡)；num / anum 是每行 16 个数；decks 每行一个原型序号（候选八行转着来，我的卡组行 0）；
    roll 是往后模拟的四个结果（终结、威胁、崩了、没打完），给了才进 dict。"""
    n = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
    rng = np.random.default_rng(seed)
    rows = rng.integers(-1, len(VOCAB), (n, 2))
    arows = rng.integers(-1, len(VOCAB), (actions, 2)) if actions else np.zeros((0, 2), dtype=int)
    decks = [-1] * n
    for j in range(8):
        decks[S.CANDIDATE_START + j] = j % len(ARCH["names"])
    decks[S.OWN_DECK_ROW] = 0
    made = dict(seat=seat, turn=turn, kind=kind, label=label, phase=phase, value=float("nan"), hand=hand, mine=mine,
                theirs=theirs, counts=counts, actions=actions, visits=visits, decks=decks,
                rows=[(int(a), int(b)) for a, b in rows], arows=[(int(a), int(b)) for a, b in arows],
                num=rng.integers(-2, 16000, (n, S.WIDTH)).tolist(),
                anum=rng.integers(-2, 16000, (actions, S.WIDTH)).tolist())
    if roll is not None:
        made["roll"] = roll
    return made


def two_games():
    first = dict(winner=1, finished=1, turns=12, mine_arch=0, their_arch=2, mine_profile=list(range(S.PROFILE_LEN)),
                 stats=[2, 1, 1, 1, 8, 3, 0, 0], decisions=[
        decision(1, 0, 0, 0b101, 1, seed=1, hand=3, mine=0, theirs=0, counts=0, actions=0),
        decision(1, 5, 1, 0, 3, seed=2),
        decision(2, 6, 1, 1, 2, seed=3),
    ])
    second = dict(winner=0, finished=0, turns=30, mine_arch=0, their_arch=2, stats=[0] * 8,
                  decisions=[decision(2, 9, 1, -1, 2, seed=4)])
    return [first, second]


def hand_written_bytes(state_count=None, action_count=None):
    """一个字节一个字节拼的一局（一个决定），不走 write_samples：读回测试的独立写法。
    state_count / action_count 给了就把那个行数 int 换成它（造一个和头对不上的文件）。
    返回字节、状态行数 int 的位置、动作数 int 的位置。"""
    profile = [(i % 7) + 1 for i in range(S.PROFILE_LEN)]
    hand, mine, theirs, counts, actions = 1, 1, 0, 2, 3
    rows = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
    out = bytearray(S.MAGIC)
    out += struct.pack("<ii", S.WIDTH, 1)                                    # 卡表词表 1 张
    out += bytes([5]) + b"ABC_1"
    out += struct.pack("<i", 1)                                              # 原型词表 1 条：名字、职业、占比、画像
    out += bytes([4]) + b"Arch" + bytes([4]) + b"Mage" + struct.pack("<i", 9000)
    out += struct.pack(f"<{S.PROFILE_LEN}h", *profile)
    tag = "hand"
    out += bytes([len(tag)]) + tag.encode()
    out += struct.pack("<iiiii", 0, 1, 1, 10, 5)                             # 序号、打完、赢家、回合、记下的决定数
    out += struct.pack("<ii", 0, 0)                                          # 原型对
    mine_profile_at = len(out)
    out += struct.pack(f"<{S.PROFILE_LEN}h", *range(S.PROFILE_LEN))          # 我的画像
    out += struct.pack("<8i", *range(8))                                     # 每局统计
    out += struct.pack("<ii", 7, 1)                                          # 种子、先手
    out += bytes([0]) + bytes([0])                                           # 两个牌表号：不知道，空串
    out += struct.pack("<i", 0)                                              # 终局痕迹 0 对
    out += struct.pack("<i", 1)                                              # 一个决定
    out += struct.pack("<iiiiiifiiiiii", 0, 1, 4, 1, 1, 2, 0.5, hand, mine, theirs, counts, actions, 0)
    state_count_at = len(out)
    out += struct.pack("<i", state_count if state_count is not None else rows)
    out += struct.pack(f"<{rows}i", *range(rows))                            # 状态行：卡
    out += struct.pack(f"<{rows}i", *range(rows, 2 * rows))                  # 第二卡
    out += struct.pack(f"<{rows}i", *([-1] * S.OWN_DECK_ROW + [0] + list(range(8)) + [-1] * (rows - S.FIXED_ROWS)))
    out += struct.pack(f"<{rows * S.WIDTH}h", *range(rows * S.WIDTH))        # 数
    action_count_at = len(out)
    out += struct.pack("<i", action_count if action_count is not None else actions)
    out += struct.pack(f"<{actions}i", *range(actions))                      # 动作行：卡、第二卡（没有原型列）、数
    out += struct.pack(f"<{actions}i", *range(actions, 2 * actions))
    out += struct.pack(f"<{actions * S.WIDTH}h", *range(actions * S.WIDTH))
    out += struct.pack("<8i", -1, 0, 0, 1, 1, 0, 0, 0)                       # 文件尾：没打完、抛了、局数、决定数、
    out += struct.pack("<2q", 0, 0)                                          # 往后模拟、其中崩了的、没打完、两个毫秒
    return bytes(out), state_count_at, action_count_at


def synthetic(decisions=300, seed=0):
    """直接拼一个 Samples：每个决定 20 行状态（18 行固定、1 行手牌、1 行激活），普通决定另有 3 个动作（换牌的没有）；
    每 4 个里第 1 个是换牌。答案是定出来的：普通决定留第「局号 % 3」个动作，换牌在手牌那张卡的序号是偶数时留下它，
    偶数局赢、奇数局输。候选八行的原型序号是局号转着来，我的卡组行是自己的原型；每局一份画像。"""
    rng = np.random.default_rng(seed)
    games = np.arange(decisions) % 10
    state = S.FIXED_ROWS + 2                                  # 18 行固定 + 1 行手牌 + 1 行激活
    card = rng.integers(-1, len(VOCAB), (decisions, state)).astype(np.int16)
    card[:, 0] = games
    card[:, S.FIXED_ROWS] = np.arange(decisions) % len(VOCAB)
    deck = np.full((decisions, state), -1, dtype=np.int16)
    deck[:, S.CANDIDATE_START:S.CANDIDATE_START + 8] = (games[:, None] + np.arange(8)[None, :]) % len(ARCH["names"])
    deck[:, S.OWN_DECK_ROW] = games % len(ARCH["names"])
    kind = (np.arange(decisions) % 4 != 0).astype(np.int8)          # 1 是普通决定，0 是换牌
    label = np.where(kind == 0, np.arange(decisions) % 2 == 0, games % 3).astype(np.int32)
    per_decision_actions = np.where(kind == 0, 0, 3).astype(np.int64)
    astart = np.concatenate([[0], np.cumsum(per_decision_actions)]).astype(np.int64)
    actions_total = int(astart[-1])
    traces = np.empty(10, dtype=object)
    traces[:] = [[] for _ in range(10)]
    return S.Samples(
        vocab=list(VOCAB), tag="made up", card=card.reshape(-1),
        card2=rng.integers(-1, len(VOCAB), (decisions, state)).astype(np.int16).reshape(-1),
        deck=deck.reshape(-1), num=rng.integers(-2, 16000, (decisions * state, S.WIDTH)).astype(np.int16),
        start=np.arange(decisions + 1, dtype=np.int64) * state,
        acard=rng.integers(-1, len(VOCAB), actions_total).astype(np.int16),
        acard2=rng.integers(-1, len(VOCAB), actions_total).astype(np.int16),
        anum=rng.integers(-2, 16000, (actions_total, S.WIDTH)).astype(np.int16), astart=astart,
        hand=np.ones(decisions, dtype=np.int16), mine=np.zeros(decisions, dtype=np.int16), theirs=np.zeros(decisions, dtype=np.int16),
        counts=np.zeros(decisions, dtype=np.int16), actions=per_decision_actions.astype(np.int16),
        label=label, phase=np.where(kind == 0, 1, 2).astype(np.int8), kind=kind, seat=np.ones(decisions, dtype=np.int8),
        turn=np.full(decisions, 5, dtype=np.int16), value=np.full(decisions, np.nan, dtype=np.float32),
        visits=np.full(decisions, None, dtype=object),
        roll_k=np.zeros(decisions, dtype=np.int32), roll_finish=np.zeros(decisions, dtype=np.int32),
        roll_threat=np.zeros(decisions, dtype=np.int32), roll_crash=np.zeros(decisions, dtype=np.int32),
        roll_unfinished=np.zeros(decisions, dtype=np.int32),
        game=games.astype(np.int32),
        source=np.zeros(10, dtype=np.int16), winner=np.where(np.arange(10) % 2 == 0, 1, 2).astype(np.int8),
        finished=np.ones(10, dtype=np.int8),
        turns=np.full(10, 20, dtype=np.int16), mine_arch=(games % 3).astype(np.int16), their_arch=np.full(10, 2, dtype=np.int16),
        mine_profile=(np.arange(10)[:, None] + np.arange(S.PROFILE_LEN)[None, :]).astype(np.int16),
        stats=np.zeros((10, 8), dtype=np.int32),
        seed=np.zeros(10, dtype=np.int32), first=np.ones(10, dtype=np.int8),
        my_deck=np.full(10, "", dtype=object), their_deck=np.full(10, "", dtype=object), trace=traces,
        arch_names=list(ARCH["names"]), arch_classes=list(ARCH["classes"]), arch_shares=list(ARCH["shares"]),
        arch_profiles=np.array(ARCH["profiles"], dtype=np.int16),
        run=[],                                             # 合成的：没有真文件尾
    )


@contextmanager
def small_rows(state=40, actions=8):
    """学习类的测试把补空的行数调小（T.STATE_ROWS / T.ACTION_ROWS 是模块常量，Batch 构造时读）：
    序列短了快几个数量级。网络对输入的形状是中性的，导出和对拍的测试仍用真的 171 / 512。"""
    saved = T.STATE_ROWS, T.ACTION_ROWS
    T.STATE_ROWS, T.ACTION_ROWS = state, actions
    try:
        yield
    finally:
        T.STATE_ROWS, T.ACTION_ROWS = saved


@unittest.skipIf(torch is None, MISSING)
class SampleFiles(LeagueCase):
    def test_a_hand_written_file_reads_and_ends_at_the_last_byte(self):
        data, _, _ = hand_written_bytes()
        path = self.tmp_path / "hand.ls4"
        path.write_bytes(data)
        s = S.load([path])
        rows, actions = S.FIXED_ROWS + S.ACTIVATION_ROWS + 1 + 1 + 0 + 2, 3
        self.assertEqual(s.decisions, 1)
        self.assertEqual(list(s.lengths()), [rows])
        self.assertEqual(list(s.astart), [0, actions])
        self.assertEqual(list(s.actions), [actions])
        self.assertEqual(list(s.seat), [1])
        self.assertEqual(list(s.kind), [1])
        self.assertEqual(list(s.label), [1])
        self.assertEqual(list(s.phase), [2])
        self.assertEqual(list(s.turn), [4])
        self.assertEqual(s.card[:rows].tolist(), list(range(rows)))
        self.assertEqual(s.card2[:rows].tolist(), list(range(rows, 2 * rows)))
        self.assertEqual(s.deck[:rows].tolist(), [-1] * S.OWN_DECK_ROW + [0] + list(range(8)) + [-1] * (rows - S.FIXED_ROWS))
        self.assertEqual(s.num[0, 0], 0)
        self.assertEqual(s.num[rows - 1, S.WIDTH - 1], rows * S.WIDTH - 1)
        self.assertEqual(s.acard[:actions].tolist(), list(range(actions)))
        self.assertEqual(s.acard2[:actions].tolist(), list(range(actions, 2 * actions)))
        self.assertEqual(s.anum[0, 5], 5)
        self.assertEqual(s.mine_profile[0].tolist(), list(range(S.PROFILE_LEN)))
        self.assertEqual(s.arch_profiles[0].tolist(), [(i % 7) + 1 for i in range(S.PROFILE_LEN)])
        self.assertEqual(s.arch_names, ["Arch"])
        self.assertEqual(s.arch_shares, [9000])
        self.assertEqual(s.stats[0].tolist(), list(range(8)))
        self.assertEqual(list(s.winner), [1])
        self.assertEqual(list(s.finished), [1])
        self.assertEqual(list(s.turns), [10])
        self.assertEqual(list(s.mine_arch), [0])
        # 前 18 行依次 0 到 6、14、15、八个 12、16，接着手牌 7、我的随从 8、激活 13、计数 10。
        self.assertEqual(s.row_kinds()[:rows].tolist(),
                         FIXED_KINDS_ROW + [7, 8, 13, 10, 10])
        self.assertEqual(s.vocab, ["ABC_1"])
        self.assertIn("hand.ls4:hand", s.tag)

    def test_reads_back_what_the_layout_holds(self):
        games = two_games()
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", games, ARCH)
        s = S.load([self.tmp_path / "a.ls4"])
        self.assertEqual(s.decisions, 4)
        self.assertEqual(list(s.lengths()), [22, 29, 29, 29])
        self.assertEqual(list(s.astart), [0, 0, 2, 4, 6])
        self.assertEqual(list(s.actions), [0, 2, 2, 2])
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
        self.assertEqual(s.arch_profiles.tolist(), ARCH["profiles"])
        self.assertEqual(list(s.mine_arch), [0, 0])
        self.assertEqual(list(s.their_arch), [2, 2])
        self.assertEqual(s.mine_profile[0].tolist(), list(range(S.PROFILE_LEN)))     # 每局我的画像
        self.assertEqual(s.mine_profile[1].tolist(), [0] * S.PROFILE_LEN)            # 没给的是全 0
        self.assertIn("a.ls4:shard0", s.tag)
        rows = games[0]["decisions"][1]
        self.assertEqual(s.card[22:51].tolist(), [card for card, _ in rows["rows"]])
        self.assertEqual(s.card2[22:51].tolist(), [second for _, second in rows["rows"]])
        self.assertEqual(s.deck[22:51].tolist(), rows["decks"])
        self.assertEqual(s.num[22:51, 3].tolist(), [numbers[3] for numbers in rows["num"]])
        self.assertEqual(s.acard[0:2].tolist(), [card for card, _ in rows["arows"]])
        self.assertEqual(s.acard2[0:2].tolist(), [second for _, second in rows["arows"]])
        self.assertEqual(s.anum[1, 3], rows["anum"][1][3])
        self.assertEqual(s.stats[0].tolist(), games[0]["stats"])
        # 换牌决定（0 个动作）的行数是 22，普通决定是 29：18 固定 + 1 激活 + 3 手 + 1 我的 + 2 对方 + 4 计数。
        self.assertEqual(s.row_kinds()[:22].tolist(), FIXED_KINDS_ROW + [7, 7, 7, 13])
        self.assertEqual(s.row_kinds()[22:51].tolist(),
                         FIXED_KINDS_ROW + [7] * 3 + [8] + [9] * 2 + [13] + [10] * 4)
        self.assertEqual(T.usable(s).tolist(), [0, 1, 2, 3])             # 换牌决定也进（它学换牌头），普通的有动作

    def test_games_are_numbered_on_across_files_and_say_which_file(self):
        games = two_games()
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", games)
        write_samples(self.tmp_path / "b.ls4", VOCAB, "shard1", [games[0]])
        s = S.load([self.tmp_path / "a.ls4", self.tmp_path / "b.ls4"])
        self.assertEqual(list(s.game), [0, 0, 0, 1, 2, 2, 2])
        self.assertEqual(list(s.source), [0, 0, 1])
        self.assertEqual(list(s.winner), [1, 0, 1])
        self.assertEqual(s.mine_profile.shape, (3, S.PROFILE_LEN))
        self.assertEqual(s.mine_profile[2].tolist(), list(range(S.PROFILE_LEN)))

    def test_owner_files_are_named_by_their_tag(self):
        """tag 带 owner-replay 的文件（负责人真实对局转出来的样本）按 load 顺序认出序号，决定按它的局选出来。"""
        write_samples(self.tmp_path / "a.ls4", VOCAB, "owner-replay-s1-2", [two_games()[0]])
        write_samples(self.tmp_path / "b.ls4", VOCAB, "shard0", [two_games()[1]])
        s = S.load([self.tmp_path / "a.ls4", self.tmp_path / "b.ls4"])
        self.assertEqual(T.owner_sources(s.tag), [0])
        owner = np.isin(s.source[s.game], T.owner_sources(s.tag))
        self.assertEqual(int(owner.sum()), 3)          # a.ls4 一个文件，它的三个决定
        self.assertEqual(list(owner), [True, True, True, False])

    def test_who_won_is_judged_per_seat(self):
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", two_games())
        s = S.load([self.tmp_path / "a.ls4"])
        outcome = s.outcome()
        self.assertEqual(outcome[:3].tolist(), [1.0, 1.0, 0.0])
        self.assertTrue(np.isnan(outcome[3]))

    def test_a_file_that_ends_elsewhere_is_refused(self):
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", two_games())
        path = self.tmp_path / "a.ls4"
        path.write_bytes(path.read_bytes()[:-3])
        with self.assertRaisesRegex(ValueError, "layout"):
            S.load([path])

    def test_the_vocabulary_must_be_the_same_in_every_file(self):
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", two_games())
        write_samples(self.tmp_path / "b.ls4", VOCAB[:-1], "shard1", two_games())
        with self.assertRaisesRegex(ValueError, "vocabulary"):
            S.load([self.tmp_path / "a.ls4", self.tmp_path / "b.ls4"])

    def test_the_block_counts_are_cross_checked(self):
        """状态行块和动作块的行数 int 与 48 字节头里的段数对不上就报错，不静默。"""
        data, state_at, action_at = hand_written_bytes()
        bad = self.tmp_path / "state.ls4"
        raw = bytearray(data)
        struct.pack_into("<i", raw, state_at, 99)
        bad.write_bytes(raw)
        with self.assertRaisesRegex(ValueError, "state block"):
            S.load([bad])
        raw = bytearray(data)
        struct.pack_into("<i", raw, action_at, 5)
        bad = self.tmp_path / "action.ls4"
        bad.write_bytes(raw)
        with self.assertRaisesRegex(ValueError, "action block"):
            S.load([bad])

    def test_a_format_2_file_is_refused(self):
        path = self.tmp_path / "old.ls2"
        path.write_bytes(b"LSAMPLE2" + struct.pack("<i", 16) + b"the rest does not matter")
        with self.assertRaisesRegex(ValueError, "solostone-samples/4"):
            S.load([path])

    def test_only_format_4_files_are_taken(self):
        (self.tmp_path / "old.ls2").write_bytes(b"LSAMPLE2" + struct.pack("<i", 16))
        with self.assertRaisesRegex(ValueError, "no longer read"):
            S.files_in(self.tmp_path)                       # 只有格式 2 的文件：报错，不静默地空手而回
        fresh = self.tmp_path / "fresh"
        fresh.mkdir()
        write_samples(fresh / "new.ls4", VOCAB, "shard0", two_games())
        self.assertEqual([path.name for path in S.files_in(fresh)], ["new.ls4"])
        self.assertEqual(S.files_in(self.tmp_path / "missing"), [])

    def test_the_two_answer_forms_carry_the_same_decision(self):
        """同一个决定写两遍：一遍答案记下标（第 0 轮的写法），一遍记访问次数（自博弈的写法，-2）。
        读回来的局面（状态行和动作块）三列一字不差，答案各归各的列。"""
        plain = decision(1, 5, 1, 2, 3, seed=7)
        counted = decision(1, 5, 1, -2, 3, seed=7, visits=[5, 12])
        assert plain["rows"] == counted["rows"] and plain["num"] == counted["num"] and plain["decks"] == counted["decks"]
        assert plain["arows"] == counted["arows"] and plain["anum"] == counted["anum"]
        games = [dict(winner=1, finished=1, turns=12, stats=[0] * 8, decisions=[plain, counted])]
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", games)
        s = S.load([self.tmp_path / "a.ls4"])
        self.assertEqual(list(s.label), [2, -2])
        self.assertIsNone(s.visits[0])
        self.assertEqual(s.visits[1].tolist(), [5, 12])
        lengths = s.lengths()
        self.assertEqual(list(lengths), [29, 29])
        self.assertEqual(list(s.astart), [0, 2, 4])
        a, b = int(s.start[0]), int(s.start[1])
        self.assertTrue((s.card[a:a + 29] == s.card[b:b + 29]).all())
        self.assertTrue((s.card2[a:a + 29] == s.card2[b:b + 29]).all())
        self.assertTrue((s.deck[a:a + 29] == s.deck[b:b + 29]).all())
        self.assertTrue((s.num[a:a + 29] == s.num[b:b + 29]).all())
        self.assertTrue((s.acard[0:2] == s.acard[2:4]).all())
        self.assertTrue((s.acard2[0:2] == s.acard2[2:4]).all())
        self.assertTrue((s.anum[0:2] == s.anum[2:4]).all())
        kinds = s.row_kinds()[b:b + 29].tolist()
        self.assertEqual(kinds, FIXED_KINDS_ROW + [7, 7, 7, 8, 9, 9, 13, 10, 10, 10, 10])

    def test_only_the_seats_asked_for(self):
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", two_games())
        s = S.load([self.tmp_path / "a.ls4"], seats=[2])
        self.assertEqual(list(s.seat), [2, 2])
        self.assertEqual(list(s.lengths()), [29, 29])
        self.assertEqual(list(s.astart), [0, 2, 4])
        rows = two_games()[0]["decisions"][2]                   # 两个数组按同样的决定切
        self.assertEqual(s.card[0:29].tolist(), [card for card, _ in rows["rows"]])
        self.assertEqual(s.acard[0:2].tolist(), [card for card, _ in rows["arows"]])
        self.assertEqual(s.game.tolist(), [0, 1])

    def test_the_run_summary_comes_from_the_trailer_and_a_cut_file_is_refused(self):
        games = two_games()
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", games,
                      run=dict(games_crashed=2, game_ms=5000, label_ms=4000))
        s = S.load([self.tmp_path / "a.ls4"])
        # two_games 的第二局 finished=0：write_samples 的默认没打完数把它数出来（=1）。
        self.assertEqual(s.run, [dict(games_unfinished=1, games_crashed=2, games=len(games),
                                      decisions=sum(len(g["decisions"]) for g in games), rollouts=0, rollout_crashed=0,
                                      rollout_unfinished=0, game_ms=5000, label_ms=4000)])
        raw = bytearray((self.tmp_path / "a.ls4").read_bytes())
        (self.tmp_path / "cut.ls4").write_bytes(raw[:-4])
        with self.assertRaisesRegex(ValueError, "trailer"):
            S.load([self.tmp_path / "cut.ls4"])

    def test_a_game_carries_its_seed_first_player_decks_and_trace(self):
        game = dict(two_games()[0], seed=4242, first=2, mine_deck="db69f7397791", their_deck="abc012345678", trace=[(3, 2), (17, 1)])
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", [game])
        s = S.load([self.tmp_path / "a.ls4"])
        self.assertEqual((int(s.seed[0]), int(s.first[0]), s.my_deck[0], s.their_deck[0]), (4242, 2, "db69f7397791", "abc012345678"))
        self.assertEqual([tuple(pair) for pair in s.trace[0]], [(3, 2), (17, 1)])

    def test_rollout_labels_read_back_and_void_ones_are_marked(self):
        good = dict(decision(1, 5, 1, 0, 3, 1), roll=(11, 3, 1, 0), roll_k=16)   # 15 个分格 + 1 个「都不是」 = K 16
        void = dict(decision(1, 6, 1, 1, 3, 2), roll=(0, 0, 3, 5))
        plain = decision(2, 7, 1, 0, 3, 3)
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", [dict(two_games()[0], decisions=[good, void, plain])])
        s = S.load([self.tmp_path / "a.ls4"])
        self.assertEqual(s.roll_k.tolist(), [16, 8, 0])
        self.assertEqual(s.roll_finish.tolist(), [11, 0, 0])
        self.assertEqual(s.label_valid().tolist(), [True, False, False])
        other = s.roll_k - s.roll_finish - s.roll_threat - s.roll_crash - s.roll_unfinished
        self.assertEqual(other.tolist(), [1, 0, 0])          # 「都不是」是减出来的

    def test_a_format_3_file_is_refused(self):
        path = self.tmp_path / "old.ls4"
        path.write_bytes(b"LSAMPLE3" + struct.pack("<i", 16) + b"the rest does not matter")
        with self.assertRaisesRegex(ValueError, "solostone-samples/3"):
            S.read(path)


@unittest.skipIf(torch is None, MISSING)
class Batches(LeagueCase):
    def test_pads_marks_the_action_rows_and_reaches_the_device(self):
        s = synthetic(9)
        with small_rows():
            batch = T.Batch(s, s.row_kinds(), np.array([1, 4]), torch.device("cpu"))
            self.assertEqual(tuple(batch.tensors["card"].shape), (2, T.STATE_ROWS))
            self.assertEqual(tuple(batch.tensors["a_card"].shape), (2, T.ACTION_ROWS))
            self.assertEqual(tuple(batch.tensors["deck_num"].shape), (2, 9, S.PROFILE_LEN))
            self.assertEqual(batch.tensors["card"][1, 20:].tolist(), [-1] * (T.STATE_ROWS - 20))     # 补的空状态行
            self.assertEqual(batch.tensors["valid"][1].sum().item(), 20)
            self.assertEqual(batch.tensors["num"][1, 20:].abs().sum().item(), 0)
            self.assertEqual(batch.tensors["a_card"][0, 3:].tolist(), [-1] * (T.ACTION_ROWS - 3))    # 补的空动作行
            self.assertEqual(batch.tensors["a_valid"][0].sum().item(), 3.0)
            self.assertEqual(batch.tensors["is_action"][0].nonzero().flatten().tolist(), [0, 1, 2])
            self.assertEqual(batch.tensors["is_action"][1].nonzero().flatten().tolist(), [])         # 换牌决定没有动作
            self.assertEqual(batch.tensors["kind"][1, :20].tolist(), FIXED_KINDS_ROW + [7, 13])
            # 我的卡组行（第 9 行）是自己的原型，候选八行（10–17）带着原型序号（决定 1 的局号是 1：(1..8)%3），其余行是 -1
            self.assertEqual(batch.tensors["deck"][1, 9:18].tolist(), [1] + [(1 + j) % 3 for j in range(8)])
            self.assertEqual(tuple(batch.action_mask.shape), (2, T.ACTION_ROWS))    # 掩码只有动作段：logits 与动作行一一对齐
            self.assertEqual(batch.label.tolist(), s.label[[1, 4]].tolist())
            self.assertTrue(batch.has_outcome.all())

    def test_deck_num_carries_my_profile_and_the_candidate_profiles(self):
        s = synthetic(9)
        with small_rows():
            batch = T.Batch(s, s.row_kinds(), np.array([1, 4]), torch.device("cpu"))
        deck_num, deck_valid = batch.tensors["deck_num"], batch.tensors["deck_valid"]
        self.assertEqual(deck_num[0, 0].tolist(), s.mine_profile[1].astype(np.float32).tolist())   # 第 0 份是我的画像
        self.assertEqual(deck_valid[0, 0].item(), 1.0)
        for j, deck in enumerate(s.deck[1 * 20 + S.CANDIDATE_START:1 * 20 + S.CANDIDATE_START + 8]):   # 1–8 份按候选行次序
            self.assertEqual(deck_num[0, 1 + j].tolist(), s.arch_profiles[int(deck)].astype(np.float32).tolist(), j)
            self.assertEqual(deck_valid[0, 1 + j].item(), 1.0)
        s.deck[4 * 20 + S.CANDIDATE_START + 1] = -1             # 决定 4 的候选第 1 行没有原型
        with small_rows():
            batch = T.Batch(s, s.row_kinds(), np.array([4]), torch.device("cpu"))
        self.assertEqual(batch.tensors["deck_num"][0, 2].abs().sum().item(), 0.0)                  # 那一份是 0
        self.assertEqual(batch.tensors["deck_valid"][0, 2].item(), 0.0)
        self.assertEqual(batch.tensors["deck_valid"][0, 0].item(), 1.0)                            # 我的画像永远有效
        self.assertEqual(batch.tensors["deck_num"][0, 0].tolist(), s.mine_profile[4].astype(np.float32).tolist())

    def test_a_candidate_row_without_an_archetype_is_masked_out(self):
        s = synthetic(4)
        for offset in range(S.CANDIDATE_START, S.CANDIDATE_START + 8):     # 候选行没有原型：valid 是 0，网络不读
            s.deck[offset::20] = -1
        with small_rows():
            batch = T.Batch(s, s.row_kinds(), np.array([0]), torch.device("cpu"))
            self.assertEqual(batch.tensors["valid"][0, S.CANDIDATE_START:S.CANDIDATE_START + 8].tolist(), [0.0] * 8)
            self.assertEqual(batch.tensors["valid"][0].sum().item(), 12.0)
            s.deck[S.OWN_DECK_ROW::20] = -1                                    # 我的卡组行没有原型也照读
            batch = T.Batch(s, s.row_kinds(), np.array([0]), torch.device("cpu"))
            self.assertEqual(batch.tensors["valid"][0, S.OWN_DECK_ROW].item(), 1.0)

    def test_usable_drops_what_does_not_fit_and_what_has_no_action(self):
        s = synthetic(8)
        with small_rows():
            self.assertEqual(len(T.usable(s)), 8)                       # 换牌没有动作行，也进
            s.start = np.concatenate([[0], np.cumsum([20, 500, 20, 20, 20, 20, 20, 20])]).astype(np.int64)
            self.assertEqual(T.usable(s).tolist(), [0, 2, 3, 4, 5, 6, 7])      # 状态行超上限的不进
            s.start = np.arange(9, dtype=np.int64) * 20
            s.astart = np.concatenate([[0], np.cumsum([3, 20, 3, 3, 3, 3, 3, 3])]).astype(np.int64)
            self.assertEqual(T.usable(s).tolist(), [0, 2, 3, 4, 5, 6, 7])      # 动作超上限的不进
            s.astart = np.concatenate([[0], np.cumsum([3] * 8)]).astype(np.int64)
            s.actions[:] = 0
            s.kind[:] = 1
            self.assertEqual(T.usable(s).tolist(), [])

    def test_line_stats_are_one_seats_and_say_who_won(self):
        write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", two_games())
        s = S.load([self.tmp_path / "a.ls4"])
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
        s.acard[:] = -1
        s.acard2[:] = -1
        s.card[0:20] = 3                                                    # 决定 0 的状态行
        s.card2[20:40] = 4                                                  # 决定 1 的状态行
        s.acard[0:3] = 5                                                    # 决定 1 的动作行（astart 0..3）
        s.acard2[6:9] = 6                                                   # 决定 3 的动作行（astart 6..9）
        shown = T.training_cards(s, np.array([0, 1]))
        self.assertEqual(sorted(set(shown.tolist())), [-1, 3, 4, 5])
        self.assertEqual(sorted(set(T.training_cards(s, np.array([2, 3])).tolist())), [-1, 6])

    def test_weights_are_read_per_phase_and_the_rest_stay(self):
        self.assertEqual(T.weights("3=2,6=3"), {1: 1.0, 2: 1.0, 3: 2.0, 4: 2.0, 5: 2.0, 6: 3.0})
        self.assertEqual(T.weights(""), T.DEFAULT_WEIGHTS)


@unittest.skipIf(torch is None, MISSING)
class Checkpoints(LeagueCase):
    """检查点按卡牌 ID、原型名对齐：老卡逐个相同，新卡是小初值行、seen 0，离开词表的行留在 carried 里。"""

    def checkpoint(self, vocab, arch_names):
        torch.manual_seed(5)
        model = Net(len(vocab), dim=8, heads=2, layers=1, decks=max(1, len(arch_names)))
        with torch.no_grad():
            model.card.weight[0].fill_(0.5)                     # 一眼认得出的行
            model.deck.weight[0].fill_(-0.5)
            model.seen[2] = 1.0
        path = self.tmp_path / "c.pt"
        torch.save({"state": model.state_dict(), "card_ids": list(vocab), "arch_names": list(arch_names),
                    "vocab": len(vocab), "decks": max(1, len(arch_names)), "dim": 8, "heads": 2, "layers": 1,
                    "route_classes": 8}, path)
        return model, path

    def test_a_checkpoint_aligns_by_card_id_when_the_vocabulary_grows(self):
        old_vocab, old_arch = VOCAB[:8], ARCH["names"][:2]
        saved, path = self.checkpoint(old_vocab, old_arch)
        new_vocab = old_vocab + ["NEW_A", "NEW_B", "NEW_C"]
        loaded = T.load_model(path, torch.device("cpu"), card_ids=new_vocab, arch_names=["Arch B", "Arch A", "Arch C"])
        for j in range(8):                                            # 老卡逐个相同
            self.assertTrue(torch.equal(loaded.card.weight[j], saved.card.weight[j]), j)
        self.assertTrue(torch.equal(loaded.seen[:8], saved.seen))     # seen 按卡跟着走
        fresh = loaded.card.weight[8:11]
        self.assertLess(float(fresh.var()), 0.001)                    # 新卡是小初值行
        self.assertEqual(loaded.seen[8:].tolist(), [0.0, 0.0, 0.0])
        # 原型按名字：「Arch B」拿老表的第 1 行，「Arch A」拿第 0 行，新原型是新初值
        self.assertTrue(torch.equal(loaded.deck.weight[0], saved.deck.weight[1]))
        self.assertTrue(torch.equal(loaded.deck.weight[1], saved.deck.weight[0]))
        self.assertFalse(torch.equal(loaded.deck.weight[2], saved.deck.weight[0]))
        self.assertFalse(torch.equal(loaded.deck.weight[2], saved.deck.weight[1]))

    def test_cards_that_left_the_vocabulary_are_carried(self):
        saved, path = self.checkpoint(VOCAB[:8], [])
        loaded = T.load_model(path, torch.device("cpu"), card_ids=VOCAB[:4])
        self.assertEqual(sorted(loaded.carried), VOCAB[4:8])
        for j, cid in enumerate(VOCAB[4:8]):
            self.assertTrue(torch.equal(loaded.carried[cid], saved.card.weight[4 + j]))
        for j in range(4):                                            # 留下的四行照旧
            self.assertTrue(torch.equal(loaded.card.weight[j], saved.card.weight[j]))
        self.assertEqual(loaded.carried_arch, {})

    def test_a_checkpoint_without_card_ids_is_refused(self):
        _, path = self.checkpoint(VOCAB[:8], [])
        state = torch.load(path, weights_only=False)
        del state["card_ids"]
        torch.save(state, path)
        with self.assertRaisesRegex(ValueError, "card IDs"):
            T.load_model(path, torch.device("cpu"), card_ids=VOCAB[:8])

    def test_a_checkpoint_from_before_the_pointer_network_is_refused(self):
        """2b 时代的检查点没有 route_classes：装载时报清楚，不错着读。"""
        _, path = self.checkpoint(VOCAB[:8], [])
        state = torch.load(path, weights_only=False)
        del state["route_classes"]
        torch.save(state, path)
        with self.assertRaisesRegex(ValueError, "route_classes"):
            T.load_model(path, torch.device("cpu"), card_ids=VOCAB[:8])


@unittest.skipIf(torch is None, MISSING)
class Sizes(LeagueCase):
    """模型结构常数（globals 钉死的）：规模三档和 route 头的类数。"""

    def test_the_three_sizes_are_s_m_l(self):
        self.assertEqual(set(SIZES), {"S", "M", "L"})
        self.assertEqual(SIZES["S"], (96, 3, 4))
        self.assertEqual(SIZES["M"], (128, 4, 4))
        self.assertEqual(SIZES["L"], (192, 6, 8))

    def test_route_classes_defaults_to_eight(self):
        self.assertEqual(inspect.signature(Net.__init__).parameters["route_classes"].default, 8)


@unittest.skipIf(torch is None, MISSING)
class Learning(LeagueCase):
    def test_the_three_heads_learn_a_made_up_rule(self):
        torch.manual_seed(1)
        s = synthetic(160)
        model = Net(len(VOCAB), dim=32, heads=2, layers=2, decks=len(ARCH["names"]))
        optimiser = torch.optim.AdamW(model.parameters(), lr=2e-3)
        weights = torch.ones(8)
        kinds = s.row_kinds()
        with small_rows():
            for _ in range(120):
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
        s.astart = np.arange(5, dtype=np.int64) * 3                   # 四个决定各有 3 个动作
        s.acard = np.concatenate([s.acard, s.acard[:3]])
        s.acard2 = np.concatenate([s.acard2, s.acard2[:3]])
        s.anum = np.concatenate([s.anum, s.anum[:3]])
        torch.manual_seed(7)
        model = Net(len(VOCAB), dim=16, heads=2, layers=1, decks=len(ARCH["names"]))
        with torch.no_grad():
            for parameter in model.parameters():
                parameter.zero_()                                 # 全零参数：每个合法动作位置同分，取第一个
        with small_rows():
            batch = T.Batch(s, s.row_kinds(), np.array([0]), torch.device("cpu"))
            loss, _ = T.loss_of(model, batch, torch.ones(8))      # 答案 0 就是动作块里的下标：gather 不越界
            result = T.score(model, s, s.row_kinds(), np.array([0]), torch.device("cpu"))
        self.assertEqual(result["agreement"], 1.0)                # argmax = 0 = 答案：logits 与动作行一一对齐
        self.assertTrue(math.isfinite(loss.item()))


@unittest.skipIf(torch is None, MISSING)
class WinAndLoss(LeagueCase):
    """怎么赢的、怎么输的（winloss.py）：出过剑、恩佐斯上过场、恩佐斯弃掉了，各是每局统计里的第 3、4、7 个。
    这里的样本文件沿用 winloss.py 认的名字 shard<i>of6-<种子>-seat<n>.ls4（内容是格式 4；winloss 按这个扩展名找文件）。"""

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
        write_samples(self.tmp_path / "shard0of6-7-seat1.ls4", VOCAB, "shard0of6-7", [won_by_sword, lost_early])
        write_samples(self.tmp_path / "shard0of6-7-seat2.ls4", VOCAB, "shard0of6-7", [unfinished])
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
    def test_the_onnx_file_agrees_with_torch_and_carries_the_vocabularies(self):
        torch.manual_seed(2)
        model = Net(len(VOCAB), dim=16, heads=2, layers=2).eval()
        model.mark_seen(torch.tensor([0, 3, 7]))
        path = self.tmp_path / "tiny.onnx"
        export(model, path, card_vocab=VOCAB, arch_vocab=ARCH["names"])
        session = onnxruntime.InferenceSession(str(path), providers=["CPUExecutionProvider"])
        card = np.array([[0, 3, 7, 9, -1] + [-1] * (T.STATE_ROWS - 5)], dtype=np.int64)
        card2 = np.array([[3, -1, -1, -1, -1] + [-1] * (T.STATE_ROWS - 5)], dtype=np.int64)
        deck = np.full((1, T.STATE_ROWS), -1, dtype=np.int64)
        num = np.arange(T.STATE_ROWS * 16, dtype=np.float32).reshape(1, T.STATE_ROWS, 16) - 130000
        kind = np.array([[0, 1, 7, 10, 10] + [0] * (T.STATE_ROWS - 5)], dtype=np.int64)
        valid = np.array([[1] * 5 + [0] * (T.STATE_ROWS - 5)], dtype=np.float32)
        a_card = np.full((1, T.ACTION_ROWS), -1, dtype=np.int64)
        a_card[0, :2] = [3, 0]                                            # 都是见过的卡
        a_card2 = np.full((1, T.ACTION_ROWS), -1, dtype=np.int64)
        a_num = np.arange(T.ACTION_ROWS * 16, dtype=np.float32).reshape(1, T.ACTION_ROWS, 16) / 8.0 - 50.0
        a_valid = np.array([[1] * 2 + [0] * (T.ACTION_ROWS - 2)], dtype=np.float32)
        deck_num = np.arange(9 * 52, dtype=np.float32).reshape(1, 9, 52) / 7.0
        deck_valid = np.array([[1, 1, 1] + [0] * 6], dtype=np.float32)
        arrays = dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid,
                      a_card=a_card, a_card2=a_card2, a_num=a_num, a_valid=a_valid, is_action=a_valid,
                      deck_num=deck_num, deck_valid=deck_valid)
        with torch.no_grad():
            expected = [value.numpy() for value in model(**{key: torch.from_numpy(value) for key, value in arrays.items()})]
        got = session.run(list(OUTPUTS), arrays)
        for name, a, b in zip(OUTPUTS, expected, got):
            np.testing.assert_allclose(a, b, atol=1e-5, err_msg=name)
        self.assertEqual(int(got[7][0]), 1)                                  # 序号 9（card 里）没见过；动作行里的都见过
        self.assertTrue(np.isfinite(got[0][0, :2]).all())                    # 前 2 个动作有分（logits 与动作行一一对齐）
        self.assertTrue((got[0][0, 2:] < -1e8).all())                        # 不是动作的位置是 -1e9
        # 补的空行换成别的卡，结果不变。
        other = dict(arrays)
        other["card"] = card.copy()
        other["card2"] = card2.copy()
        other["a_card"] = a_card.copy()
        other["a_card2"] = a_card2.copy()
        other["card"][0, 5:] = 0
        other["card2"][0, 5:] = 1
        other["a_card"][0, 2:] = 2
        other["a_card2"][0, 2:] = 4
        padded = session.run(list(OUTPUTS), other)
        np.testing.assert_allclose(padded[0], got[0], atol=1e-5)
        self.assertEqual(int(padded[7][0]), 1)
        # 批的大小不定。
        bigger = session.run(list(OUTPUTS), {key: np.concatenate([value, value]) for key, value in arrays.items()})
        np.testing.assert_allclose(bigger[0][1], got[0][0], atol=1e-5)
        # 元数据里的词表：C# 建会话时核对的就是这三条约定串。
        props = {prop.key: prop.value for prop in onnx.load(str(path)).metadata_props}
        self.assertEqual(sorted(props), ["arch_vocab", "card_vocab", "deck_profile_len"])
        self.assertEqual(props["card_vocab"].split("\n"), VOCAB)
        self.assertEqual(props["arch_vocab"].split("\n"), ARCH["names"])
        self.assertEqual(props["deck_profile_len"], "52")

    def test_parity_passes_on_its_own_dump_and_refuses_a_changed_one(self):
        torch.manual_seed(3)
        model = Net(len(VOCAB), dim=16, heads=2, layers=2, decks=1).eval()   # 这个局面没有原型行，词表给 1
        weights = self.tmp_path / "tiny.pt"
        torch.save({"state": model.state_dict(), "card_ids": list(VOCAB), "arch_names": [],
                    "vocab": len(VOCAB), "decks": 1, "dim": 16, "heads": 2, "layers": 2, "route_classes": 8}, weights)
        export(model, self.tmp_path / "tiny.onnx", card_vocab=VOCAB)
        rng = np.random.default_rng(4)
        lines = []
        with torch.no_grad():
            for n_hand, n_actions in ((3, 2), (4, 0), (0, 5)):
                rows = S.FIXED_ROWS + S.ACTIVATION_ROWS + n_hand
                card, card2 = rng.integers(-1, len(VOCAB), (1, T.STATE_ROWS)), rng.integers(-1, len(VOCAB), (1, T.STATE_ROWS))
                deck = np.full((1, T.STATE_ROWS), -1, dtype=np.int64)
                num = rng.integers(-2, 16000, (1, T.STATE_ROWS, S.WIDTH)).astype(np.float32)
                kind = np.zeros((1, T.STATE_ROWS), dtype=np.int64)
                kind[0, :rows] = S.row_kinds(np.arange(rows), n_hand, 0, 0, 0)
                valid, a_valid, action = (np.zeros((1, T.STATE_ROWS if name == "valid" else T.ACTION_ROWS), dtype=np.float32)
                                          for name in ("valid", "a_valid", "action"))
                valid[0, :rows] = 1
                valid[0, :rows][(kind[0, :rows] == S.CANDIDATE_KIND) & (deck[0, :rows] < 0)] = 0   # 候选行没有原型不进网络
                a_card = np.full((1, T.ACTION_ROWS), -1, dtype=np.int64)
                a_card2 = np.full((1, T.ACTION_ROWS), -1, dtype=np.int64)
                a_card[0, :n_actions] = rng.integers(-1, len(VOCAB), n_actions)
                a_card2[0, :n_actions] = rng.integers(-1, len(VOCAB), n_actions)
                a_num = rng.integers(-2, 16000, (1, T.ACTION_ROWS, S.WIDTH)).astype(np.float32)
                a_valid[0, :n_actions] = 1
                action[0, :n_actions] = 1
                deck_num = np.zeros((1, 9, S.PROFILE_LEN), dtype=np.float32)   # 画像随 dump 一起写：两边吃同一份输入
                deck_valid = np.zeros((1, 9), dtype=np.float32)
                card[0, rows:], card2[0, rows:] = -1, -1
                num[0, rows:] = 0                              # 补的空行照模拟器的摆法
                arrays = dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid,
                              a_card=a_card, a_card2=a_card2, a_num=a_num, a_valid=a_valid, is_action=action,
                              deck_num=deck_num, deck_valid=deck_valid)
                logits, value, win_now, lose_soon, keep, belief, route, _ = model(
                    **{key: torch.from_numpy(value) for key, value in arrays.items()})
                lines.append(json.dumps(dict(
                    Card=card[0, :rows].tolist(), Card2=card2[0, :rows].tolist(), Deck=deck[0, :rows].tolist(),
                    Num=num[0, :rows].astype(int).tolist(), Hand=n_hand, Mine=0, Theirs=0, Counts=0,
                    ActionCard=a_card[0, :n_actions].tolist(), ActionCard2=a_card2[0, :n_actions].tolist(),
                    ActionNum=a_num[0, :n_actions].astype(int).tolist(),
                    DeckProfiles=deck_num[0].tolist(), DeckValid=deck_valid[0].tolist(),
                    logits=np.round(logits.numpy()[0, :n_actions], 6).tolist(),
                    value=round(float(value), 6), win_now=round(float(win_now), 6), lose_soon=round(float(lose_soon), 6),
                    keep=np.round(keep.numpy()[0], 6).tolist(),
                    belief=np.round(belief.numpy()[0], 6).tolist(), route=np.round(route.numpy()[0], 6).tolist())))
        dump = self.tmp_path / "dump.jsonl"
        dump.write_text("dumped 3 decisions\n" + "\n".join(lines) + "\n", encoding="utf-8")
        self.assertEqual(T.main(["parity", "--model", str(weights), "--dump", str(dump)]), 0)
        changed = json.loads(lines[0])
        changed["logits"][0] += 0.01
        dump.write_text("\n".join([json.dumps(changed)] + lines[1:]), encoding="utf-8")
        self.assertEqual(T.main(["parity", "--model", str(weights), "--dump", str(dump)]), 1)


if __name__ == "__main__":
    unittest.main()
