"""训练器(tools/league/train)的测试：格式 5 的样本文件读回来是不是写出去的那样；标签和输入分开放、没有标签的决定不进对应那一项；
留出按种子切；路线聚类只用训练一边的赢局；检查点按卡牌 ID 和原型名对齐；头集；七个头学得会一条编出来的规则；
round-6 的 value 分布头（two-hot 交叉熵、旧标量检查点的迁移探针两条路、旗标关着时输出照旧）；
评估表的各个量和五条验收线；导出的 ONNX（13 个输入、词表在元数据里）、对拍和 proof 用的 fixture。
torch 和 onnxruntime 只在训练用的虚拟环境里，系统 Python 没有 onnx：没有就整组跳过。"""
import argparse
import contextlib
import copy
import dataclasses
import gc
import hashlib
import io
import json
import math
import os
import shutil
import struct
import sys
import tempfile
import unittest
from contextlib import contextmanager
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league.train import vc_runtime  # noqa: E402,F401   必须在 numpy、torch 之前：见那个文件的说明
from league_case import LeagueCase
import league.train.samples as samples_module  # noqa: E402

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
    from league.train import batches as B
    from league.train import fitting as C
    from league.train import corpus as Corpus
    from league.train.selection import METRICS
    from league.train import evaluation as E
    from league.train import winloss as W
    from league.train import model as M
    from league.train.model import HEAD_SETS, INPUTS, OUTPUTS, SIZES, Net, export

MISSING = "torch and onnxruntime are not in this Python (the training venv has them)"
NO_RUNTIME = "onnx and onnxruntime are not both in this Python (the training venv has them): the ONNX export needs onnx"
VOCAB = [f"CARD_{i:02d}" for i in range(20)]
SVOCAB = [f"SYN_{i:02d}" for i in range(40)]      # 合成数据的卡：0–9 是状态行和正确动作的卡，11–12 是诱饵动作的，20 起是局号
# 合成数据的原型画像，量级照真实文件头量的（第 0 轮的 32 个原型：0 到 82、均值 3.7、四成是 0）。画像投影在卡组行和候选行的
# 向量里本来就占大头：画像的数再大一个量级，候选行里的证据（第 0 格）就被它淹没，信念头学不动（探针实测：
# 画像 rms 150 时信念停在 0.20，rms 11 时到 1.0）。
SYN_PROFILES = np.array([[82 if j == 0 else 48 if j == 2 else (3 * i + j) % 17 for j in range(52)] for i in range(3)], dtype=np.int16)
SYN_PROFILES[:, ::9] = 0

ARCH = dict(names=["Arch A", "Arch B", "Arch C"], classes=["Warlock", "Warlock", "Mage"], shares=[5000, 3000, 2000],
            profiles=[[100 * i + j for j in range(52)] for i in range(3)])

FIXED_KINDS_ROW = [0, 14, 15, 1, 2, 3, 4, 5, 6, 16] + [12] * 8        # 固定 18 行的种类，照 Observation.Kind 的摆法
CPU = None if torch is None else torch.device("cpu")
TEST_CACHE = None                     # 这组测试的样本缓存放在哪个临时目录（setUpModule）


def setUpModule():
    """样本缓存挪到临时目录：测试不往仓库的 private/train-run/cache 里写东西。"""
    global TEST_CACHE
    TEST_CACHE = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
    os.environ["SOLOSTONE_SAMPLE_CACHE"] = TEST_CACHE.name
    if torch is not None:
        S.VERBOSE = False


def tearDownModule():
    if TEST_CACHE is not None:
        if os.environ.get("SOLOSTONE_SAMPLE_CACHE") == TEST_CACHE.name:
            del os.environ["SOLOSTONE_SAMPLE_CACHE"]
        gc.collect()                      # 映射文件的句柄跟着 Samples 一起放掉，Windows 才删得动
        TEST_CACHE.cleanup()


def write_samples(path, vocab, tag, games, arch=None, run=None):
    """照 solostone-samples/5 写一份小文件。arch 是原型词表（names/classes/shares/profiles，不给了空表）；
    run 是文件尾，缺的数里 games_unfinished 数 finished == 0 的局、decisions 数全部局的决定数，其余全 0。
    每一局：winner、finished、turns、steps、mine_arch、their_arch、我的画像（52 个 short）、stats、seed、first、
    两个牌表号、终局痕迹、decisions；一个决定接一个决定：头（各段几行加往后模拟的局数，再加格式 5 的质量块 8 个 int：
    决定的 q 键——q_flags、attempts、completed、refused、voided、fault、dead、unindexed，缺省全 0）、状态行块（行数 int，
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
            out += struct.pack("<I7i", *d.get("q", (0, 0, 0, 0, 0, 0, 0, 0)))   # 格式 5 的质量块：守恒 attempts == completed + refused + dead + voided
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
    out += struct.pack(f"<{S.PROFILE_LEN}h", *range(S.PROFILE_LEN))          # 我的画像
    out += struct.pack("<8i", *range(8))                                     # 每局统计
    out += struct.pack("<ii", 7, 1)                                          # 种子、先手
    out += bytes([0]) + bytes([0])                                           # 两个牌表号：不知道，空串
    out += struct.pack("<i", 0)                                              # 终局痕迹 0 对
    out += struct.pack("<i", 1)                                              # 一个决定
    out += struct.pack("<iiiiiifiiiiii", 0, 1, 4, 1, 1, 2, 0.5, hand, mine, theirs, counts, actions, 0)
    out += struct.pack("<I7i", S.Q_REFUSED_LEAF, 16, 12, 4, 0, 0, 0, 0)      # 格式 5 的质量块：16 次尝试，4 个停在拒答叶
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
    out += struct.pack("<2q", 0, 0)                                          # 往后模拟、其中崩了、没打完、两个毫秒
    return bytes(out), state_count_at, action_count_at


@unittest.skipIf(torch is None, MISSING)
class RowKindsChunkInvarianceTests(LeagueCase):
    def test_row_kinds_chunk_size_invariant(self):
        """row_kinds 分块算 position 时必须用块内相对起点（12-22 审计发现：减了绝对 start，
        第 50,000 行起 kind 全错）。不同 KIND_CHUNK 必须产出逐位相同的行种类。"""
        s = synthetic(decisions=2800, seed=11, games=280, minions=3)
        self.assertGreater(s.rows, samples_module.KIND_CHUNK)
        ref = s.row_kinds()
        old = samples_module.KIND_CHUNK
        try:
            for chunk in (20000, 7000, 120000):
                samples_module.KIND_CHUNK = chunk
                self.assertTrue(
                    np.array_equal(ref, s.row_kinds()),
                    f"row_kinds differs at KIND_CHUNK={chunk}",
                )
        finally:
            samples_module.KIND_CHUNK = old


def synthetic(decisions=300, seed=0, games=10, minions=0):
    """直接拼一个 Samples（给标签、批次、学习、评估表的测试）。每个决定的状态行：18 行固定、1 行手牌（第 18 行）、
    minions 行我的随从、minions 行对方的随从、1 行激活；普通决定另有 3 个动作（换牌的没有）。
    答案都是定出来的、能从输入里学到的（卡见 SVOCAB）：
      价值   偶数局赢、奇数局输；全局行（第 0 行）的卡是 20 + 局号。
      策略   普通决定留「卡和手牌那张卡相同」的动作，它在动作块里的位置是决定号 % 3；另两个动作的卡是 11、12（状态行里没有）。
      换牌   手牌那张卡（决定号 % 10）是偶数时留下。
      信念   对方的原型是局号 % 3；候选八行的原型序号恒是 0、1、2、0、…，候选第「对方的原型」行的第 0 格是 1（前三个候选
            各是一个不同的原型，所以恰好一行是 1），那一行就是答案。
      终结 / 威胁   普通决定里决定号 % 5 == 1 的带往后模拟的标签（K 16）：决定号 % 10 == 1 的终结（全局行第 0 格是 1）、
                  % 10 == 6 的威胁（第 1 格是 1），其余都是「都不是」。
      路线   赢了的局里局号 % 4 == 0 的终局痕迹是卡 3 一张、% 4 == 2 的是卡 5 两张；输了的局是卡 7。
    种子是局号加 1，先后手是局号 % 2 加 1，牌表号都是 "deck-A"。"""
    rng = np.random.default_rng(seed)
    game = (np.arange(decisions) % games).astype(np.int32)
    numbered = np.arange(decisions)
    state = S.FIXED_ROWS + 1 + 2 * minions + S.ACTIVATION_ROWS
    card = rng.integers(0, 10, (decisions, state)).astype(np.int16)
    card2 = rng.integers(0, 10, (decisions, state)).astype(np.int16)
    card[:, 0], card2[:, 0] = 20 + game, 20 + game
    held = (numbered % 10).astype(np.int16)
    card[:, S.FIXED_ROWS], card2[:, S.FIXED_ROWS] = held, held
    deck = np.full((decisions, state), -1, dtype=np.int16)
    deck[:, S.CANDIDATE_START:S.CANDIDATE_START + 8] = np.arange(8) % 3
    deck[:, S.OWN_DECK_ROW] = game % 3
    kind = (numbered % 4 != 0).astype(np.int8)                      # 1 是普通决定，0 是换牌
    their = (game % 3).astype(np.int16)
    per_decision_actions = np.where(kind == 0, 0, 3).astype(np.int16)
    astart = np.concatenate([[0], np.cumsum(per_decision_actions)]).astype(np.int64)
    owners = np.repeat(np.nonzero(kind == 1)[0], 3)                 # 每个普通决定的 3 个动作行
    seats = np.tile(np.arange(3), len(owners) // 3)
    right = seats == owners % 3                                      # 对的动作在动作块里的位置
    acard = np.where(right, held[owners], 11).astype(np.int16)
    acard2 = np.where(right, held[owners], 12).astype(np.int16)
    label = np.where(kind == 0, held % 2 == 0, numbered % 3).astype(np.int32)
    num = rng.integers(-2, 40, (decisions, state, S.WIDTH)).astype(np.int16)
    for j in range(8):
        num[:, S.CANDIDATE_START + j, 0] = j == their
    labelled = (kind == 1) & (numbered % 5 == 1)
    finish, threat = labelled & (numbered % 10 == 1), labelled & (numbered % 10 == 6)
    num[:, 0, 0], num[:, 0, 1] = finish, threat
    won = np.arange(games) % 2 == 0
    traces = np.array([([(3, 1)] if g % 4 == 0 else [(5, 2)]) if won[g] else [(7, 1)] for g in range(games)], dtype=object)
    mine = np.full(decisions, minions, dtype=np.int16)
    return S.Samples(
        vocab=list(SVOCAB), tag="made up", card=card.reshape(-1), card2=card2.reshape(-1), deck=deck.reshape(-1),
        num=num.reshape(-1, S.WIDTH), start=np.arange(decisions + 1, dtype=np.int64) * state,
        acard=acard, acard2=acard2, anum=rng.integers(-2, 40, (int(astart[-1]), S.WIDTH)).astype(np.int16), astart=astart,
        hand=np.ones(decisions, dtype=np.int16), mine=mine, theirs=mine.copy(), counts=np.zeros(decisions, dtype=np.int16),
        actions=per_decision_actions, label=label, phase=np.where(kind == 0, 1, 2).astype(np.int8), kind=kind,
        seat=np.ones(decisions, dtype=np.int8), turn=np.where(kind == 0, 0, numbered % 20 + 1).astype(np.int16),
        value=np.full(decisions, np.nan, dtype=np.float32), visits=np.full(decisions, None, dtype=object),
        roll_k=np.where(labelled, 16, 0).astype(np.int32), roll_finish=np.where(finish, 16, 0).astype(np.int32),
        roll_threat=np.where(threat, 16, 0).astype(np.int32), roll_crash=np.zeros(decisions, dtype=np.int32),
        roll_unfinished=np.zeros(decisions, dtype=np.int32), game=game,
        source=np.zeros(games, dtype=np.int16), winner=np.where(won, 1, 2).astype(np.int8), finished=np.ones(games, dtype=np.int8),
        turns=(12 + np.arange(games) % 6).astype(np.int16), mine_arch=(np.arange(games) % 3).astype(np.int16), their_arch=their,
        mine_profile=((np.arange(games)[:, None] + np.arange(S.PROFILE_LEN)[None, :]) % 17).astype(np.int16),
        stats=np.zeros((games, 8), dtype=np.int32),
        seed=np.arange(1, games + 1, dtype=np.int32), first=(1 + np.arange(games) % 2).astype(np.int8),
        my_deck=np.full(games, "deck-A", dtype=object), their_deck=np.full(games, "", dtype=object), trace=traces,
        arch_names=list(ARCH["names"]), arch_classes=list(ARCH["classes"]), arch_shares=list(ARCH["shares"]),
        arch_profiles=SYN_PROFILES.copy(),
        run=[],                                             # 合成的：没有真文件尾
    )


def small_model(head_set="v2", dim=8, decks=3):
    return Net(len(SVOCAB), dim=dim, heads=2, layers=1, decks=decks, head_set=head_set)


def seeded_records(count):
    """count 份记录，一个种子两份（两个座位）：同一个种子先手相同、赢家相同（种子 % 3 == 0 是一号位赢，否则二号位）。"""
    records = []
    for g in range(count):
        seed, seat = 1000 + g // 2, 1 + g % 2
        winner = 1 if (g // 2) % 3 == 0 else 2
        # 这些是已知质量且正常结束的合成对局，写入 finished 和 Known 两个位。
        records.append(dict(winner=winner, finished=1 | 2, turns=12 + g % 5, mine_arch=0, their_arch=2, stats=[0] * 8, seed=seed,
                            first=1 + (g // 2) % 2, mine_deck="deck-A", trace=[(3, 1)] if winner == seat else [(7, 1)],
                            decisions=[decision(seat, 0, 0, 0b11, 1, seed=seed, hand=2, mine=0, theirs=0, counts=0, actions=0),
                                       decision(seat, 3, 1, 1, 2, seed=seed + 1, roll=(16, 0, 0, 0)) if winner == seat else
                                       decision(seat, 3, 1, 1, 2, seed=seed + 1)]))
    return records


def traced(winner, turns, trace, deck="deck-A", their=2, seed=1, first=1):
    """一局只记了一个换牌决定的记录：路线聚类的测试看的是终局痕迹和回合数。"""
    return dict(winner=winner, finished=1, turns=turns, mine_arch=0, their_arch=their, stats=[0] * 8, seed=seed, first=first,
                mine_deck=deck, trace=trace,
                decisions=[decision(1, 0, 0, 1, 1, seed=seed, hand=2, mine=0, theirs=0, counts=0, actions=0)])


@contextmanager
def small_rows(state=40, actions=8):
    """学习类的测试把补空的行数调小（B.STATE_ROWS / B.ACTION_ROWS 是模块常量，Batch 构造时读）：
    序列短了快几个数量级。网络对输入的形状是中性的，导出和对拍的测试仍用真的 171 / 512。"""
    saved = B.STATE_ROWS, B.ACTION_ROWS
    B.STATE_ROWS, B.ACTION_ROWS = state, actions
    try:
        yield
    finally:
        B.STATE_ROWS, B.ACTION_ROWS = saved


@contextmanager
def quiet():
    """把命令行的打印收进一个字符串（测试要读其中的几行）。"""
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        yield buffer


def routes_for(s, classes=2, won=None):
    return S.Routes.fit(s, np.nonzero(s.won() if won is None else won)[0], classes=classes, min_games=2)


def cache_games():
    """缓存测试用的 7 局：两个座位，5 号没打完；访问次数的答案（-2，三个动作）、没有答案的、往后模拟的标签都有；
    换牌 1 到 3 行手牌，普通决定 1 到 3 个动作、随从和计数各不同。"""
    made = []
    for g in range(7):
        seat = 1 + g % 2
        decisions = [decision(seat, 0, 0, 0b101, 1, seed=20 + g, hand=1 + g % 3, mine=0, theirs=0, counts=0, actions=0),
                     decision(seat, 3 + g, 1, g % 2, 2, seed=30 + g, hand=1 + g % 2, mine=g % 2, theirs=(g + 1) % 2, counts=g % 3,
                              actions=1 + g % 3)]
        if g == 1:
            decisions.append(dict(decision(seat, 9, 1, -2, 2, seed=40, actions=3, visits=[3, 9, 4]), roll=(8, 4, 4, 0)))
        if g == 4:
            decisions.append(decision(seat, 9, 1, -1, 2, seed=41))
        made.append(dict(winner=seat if g % 3 == 0 else 3 - seat, finished=0 if g == 5 else 1, turns=10 + g, mine_arch=g % 3,
                         their_arch=(g + 1) % 3, mine_profile=[g % 7] * S.PROFILE_LEN, stats=[g, 1, 0, 0, 0, 0, 0, 0], seed=100 + g,
                         first=1 + g % 2, mine_deck="deck-A" if g % 2 else "deck-B", their_deck="",
                         trace=[(3, 1)] if g % 2 else [(5, 2), (9, 1)], decisions=decisions))
    return made


def same_column(a, b) -> bool:
    """Samples 的一列相等：object 数组逐个比（访问次数那列是按需解出来的），浮点带 nan 比。"""
    if isinstance(a, S.Ragged) or isinstance(b, S.Ragged):
        return len(a) == len(b) and all(same_column(a[i], b[i]) for i in range(len(a)))
    if isinstance(a, np.ndarray) and a.dtype == object:
        return a.shape == b.shape and getattr(b, "dtype", None) == object and all(same_column(x, y) for x, y in zip(a.reshape(-1), b.reshape(-1)))
    if isinstance(a, np.ndarray):
        return a.dtype == b.dtype and a.shape == b.shape and np.array_equal(a, b, equal_nan=a.dtype.kind == "f")
    return a == b


def same_samples(a, b, note=""):
    """两个 Samples 的每一列都相等（缓存对解码的比法）；不相等时报出是哪一列。"""
    for field in dataclasses.fields(S.Samples):
        if field.name not in ("state_table", "action_table", "cache"):
            assert same_column(getattr(a, field.name), getattr(b, field.name)), (note, field.name)


@unittest.skipIf(torch is None, MISSING)
class SampleFiles(LeagueCase):
    def test_a_hand_written_file_reads_and_ends_at_the_last_byte(self):
        data, _, _ = hand_written_bytes()
        path = self.tmp_path / "hand.ls5"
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
        # 格式 5 的质量块逐列读回；碰过拒答叶的决定 refused() 为真。
        self.assertEqual((list(s.q_flags), list(s.q_attempts), list(s.q_completed), list(s.q_refused), list(s.q_voided),
                          list(s.q_fault), list(s.q_dead), list(s.q_unindexed)),
                         ([S.Q_REFUSED_LEAF], [16], [12], [4], [0], [0], [0], [0]))
        self.assertEqual(s.refused().tolist(), [True])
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
        self.assertEqual((int(s.seed[0]), int(s.first[0])), (7, 1))
        self.assertEqual(list(s.winner), [1])
        self.assertEqual(list(s.finished), [1])
        self.assertEqual(list(s.turns), [10])
        # 前 18 行依次 0 到 6、14、15、八个 12、16，接着手牌 7、我的随从 8、激活 13、计数 10。
        self.assertEqual(s.row_kinds()[:rows].tolist(), FIXED_KINDS_ROW + [7, 8, 13, 10, 10])
        self.assertEqual(s.vocab, ["ABC_1"])
        self.assertIn("hand.ls5:hand", s.tag)
        # 只走头的量法和读出来的一致：局数、决定数、状态行、动作行。
        self.assertEqual({key: value for key, value in S.measure(path).items() if key in ("games", "decisions", "rows", "arows")},
                         dict(games=1, decisions=1, rows=rows, arows=actions))

    def test_reads_back_what_the_layout_holds(self):
        games = two_games()
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", games, ARCH)
        s = S.load([self.tmp_path / "a.ls5"])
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
        self.assertIn("a.ls5:shard0", s.tag)
        rows = games[0]["decisions"][1]
        self.assertEqual(s.card[22:51].tolist(), [card for card, _ in rows["rows"]])
        self.assertEqual(s.card2[22:51].tolist(), [second for _, second in rows["rows"]])
        self.assertEqual(s.deck[22:51].tolist(), rows["decks"])
        self.assertEqual(s.num[22:51, 3].tolist(), [numbers[3] for numbers in rows["num"]])
        self.assertEqual(s.acard[0:2].tolist(), [card for card, _ in rows["arows"]])
        self.assertEqual(s.acard2[0:2].tolist(), [second for _, second in rows["arows"]])
        self.assertEqual(s.anum[1, 3], rows["anum"][1][3])
        self.assertEqual(s.stats[0].tolist(), games[0]["stats"])
        self.assertEqual([tuple(pair) for pair in s.trace[0]], [])
        # 换牌决定（0 个动作）的行数是 22，普通决定是 29：18 固定 + 1 激活 + 3 手 + 1 我的 + 2 对方 + 4 计数。
        self.assertEqual(s.row_kinds()[:22].tolist(), FIXED_KINDS_ROW + [7, 7, 7, 13])
        self.assertEqual(s.row_kinds()[22:51].tolist(), FIXED_KINDS_ROW + [7] * 3 + [8] + [9] * 2 + [13] + [10] * 4)
        self.assertEqual(T.usable(s).tolist(), [0, 1, 2, 3])             # 换牌决定也进（它学换牌头），普通的有动作
        measured = S.measure(self.tmp_path / "a.ls5")
        self.assertEqual((measured["games"], measured["decisions"], measured["rows"], measured["arows"]), (2, 4, 109, 6))
        self.assertEqual(measured["run"], s.run[0])

    def test_games_are_numbered_on_across_files_and_say_which_file(self):
        games = two_games()
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", games)
        write_samples(self.tmp_path / "b.ls5", VOCAB, "shard1", [games[0]])
        s = S.load([self.tmp_path / "a.ls5", self.tmp_path / "b.ls5"])
        self.assertEqual(list(s.game), [0, 0, 0, 1, 2, 2, 2])
        self.assertEqual(list(s.source), [0, 0, 1])
        self.assertEqual(list(s.winner), [1, 0, 1])
        self.assertEqual(s.mine_profile.shape, (3, S.PROFILE_LEN))
        self.assertEqual(s.mine_profile[2].tolist(), list(range(S.PROFILE_LEN)))
        self.assertEqual([part["games"] for part in s.run], [2, 1])
        self.assertEqual(list(s.lengths()), [22, 29, 29, 29, 22, 29, 29])     # 第二份文件接着写，行数从 start 的差来

    def test_owner_files_are_named_by_their_tag(self):
        """tag 带 owner-replay 的文件（负责人真实对局转出来的样本）按 load 顺序认出序号，决定按它的局选出来。"""
        write_samples(self.tmp_path / "a.ls5", VOCAB, "owner-replay-s1-2", [two_games()[0]])
        write_samples(self.tmp_path / "b.ls5", VOCAB, "shard0", [two_games()[1]])
        s = S.load([self.tmp_path / "a.ls5", self.tmp_path / "b.ls5"])
        self.assertEqual(T.owner_sources(s.tag), [0])
        owner = np.isin(s.source[s.game], T.owner_sources(s.tag))
        self.assertEqual(list(owner), [True, True, True, False])

    def test_who_won_is_judged_per_seat_and_a_finished_tie_is_half(self):
        games = two_games() + [dict(winner=0, finished=1, turns=90, stats=[0] * 8, decisions=[decision(1, 4, 1, 0, 2, seed=9)])]
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", games)
        s = S.load([self.tmp_path / "a.ls5"])
        outcome = s.outcome()
        self.assertEqual(outcome[:3].tolist(), [1.0, 1.0, 0.0])
        self.assertTrue(np.isnan(outcome[3]))                           # 没打完的没有标签
        self.assertEqual(outcome[4], 0.5)                               # 打完了的平局记 0.5（评估器设计第 6 节）
        self.assertEqual(s.won().tolist(), [False, False, False])       # 0 号局两个座位都做过决定：按最后一个决定的座位（2）算，没赢
        games[0]["decisions"] = games[0]["decisions"][:2]                # 只留一号位的决定：这份记录的主角就是一号位
        write_samples(self.tmp_path / "b.ls5", VOCAB, "shard0", games)
        self.assertEqual(S.load([self.tmp_path / "b.ls5"]).won().tolist(), [True, False, False])

    def test_a_file_that_ends_elsewhere_is_refused(self):
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", two_games())
        path = self.tmp_path / "a.ls5"
        path.write_bytes(path.read_bytes()[:-3])
        with self.assertRaisesRegex(ValueError, "layout"):
            S.load([path])

    def test_a_cut_inside_the_head_or_the_games_is_refused_by_byte(self):
        """截在文件头里、截在正文里：都是 ValueError，说出停在哪一字节（不是一个 IndexError）。"""
        data, _, _ = hand_written_bytes()
        (self.tmp_path / "head.ls5").write_bytes(data[:30])
        with self.assertRaisesRegex(ValueError, r"head stops at byte 31 of 30.*layout"):
            S.load([self.tmp_path / "head.ls5"])
        (self.tmp_path / "body.ls5").write_bytes(data[:400])
        with self.assertRaisesRegex(ValueError, r"games stop at byte \d+ of 400.*layout"):
            S.load([self.tmp_path / "body.ls5"])
        with self.assertRaises(ValueError):
            S.measure(self.tmp_path / "body.ls5")

    def test_the_vocabulary_must_be_the_same_in_every_file(self):
        """词表不同的文件不再拒收（按卡牌 ID 合并集，见 VocabularyUnion）；这里钉的反面是：一份文件的行引用了
        它自己词表里没有的 ID（写坏的两件套），加载立刻报人话，不静默错位。"""
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", two_games())
        write_samples(self.tmp_path / "b.ls5", VOCAB[:-1], "shard1", two_games())   # 行里的卡越出这份文件的字典
        with self.assertRaisesRegex(ValueError, "vocabulary"):
            S.load([self.tmp_path / "a.ls5", self.tmp_path / "b.ls5"])

    def test_the_block_counts_are_cross_checked(self):
        """状态行块和动作块的行数 int 与 52 字节头里的段数对不上就报错，不静默。"""
        data, state_at, action_at = hand_written_bytes()
        bad = self.tmp_path / "state.ls5"
        raw = bytearray(data)
        struct.pack_into("<i", raw, state_at, 99)
        bad.write_bytes(raw)
        with self.assertRaisesRegex(ValueError, "state block holds 99 rows, its head says 23"):
            S.load([bad])
        raw = bytearray(data)
        struct.pack_into("<i", raw, action_at, 5)
        bad = self.tmp_path / "action.ls5"
        bad.write_bytes(raw)
        with self.assertRaisesRegex(ValueError, "action block holds 5 rows, its head says 3"):
            S.load([bad])

    def test_a_format_2_file_is_refused(self):
        path = self.tmp_path / "old.ls2"
        path.write_bytes(b"LSAMPLE2" + struct.pack("<i", 16) + b"the rest does not matter")
        with self.assertRaisesRegex(ValueError, "solostone-samples/5"):
            S.load([path])

    def test_a_format_4_file_is_refused_with_the_resample_remedy(self):
        """格式 4 没有决定头的质量块：单独报「重采」，不混进一般旧格式的说法。"""
        path = self.tmp_path / "old.ls4"
        path.write_bytes(b"LSAMPLE4" + struct.pack("<i", 16) + b"the rest does not matter")
        with self.assertRaisesRegex(ValueError, "solostone-samples/4.*resample"):
            S.load([path])

    def test_only_format_5_files_are_taken(self):
        (self.tmp_path / "old.ls2").write_bytes(b"LSAMPLE2" + struct.pack("<i", 16))
        with self.assertRaisesRegex(ValueError, "no longer read"):
            S.files_in(self.tmp_path)                       # 只有格式 2 的文件：报错，不静默地空手而回
        stale = self.tmp_path / "stale"
        stale.mkdir()
        write_samples(stale / "new.ls5", VOCAB, "shard0", two_games())
        (stale / "old.ls4").write_bytes(b"LSAMPLE4" + struct.pack("<i", 16))
        with self.assertRaisesRegex(ValueError, "old.ls4.*resample"):
            S.files_in(stale)                               # 格式 4 的文件混在新文件里：按名字点出来，不静默跳过
        fresh = self.tmp_path / "fresh"
        fresh.mkdir()
        write_samples(fresh / "new.ls5", VOCAB, "shard0", two_games())
        self.assertEqual([path.name for path in S.files_in(fresh)], ["new.ls5"])
        self.assertEqual(S.files_in(self.tmp_path / "missing"), [])

    def test_the_two_answer_forms_carry_the_same_decision(self):
        """同一个决定写两遍：一遍答案记下标（第 0 轮的写法），一遍记访问次数（自博弈的写法，-2）。
        读回来的局面（状态行和动作块）三列一字不差，答案各归各的列；一局里有两个访问次数的决定也各是各的那串数。"""
        plain = decision(1, 5, 1, 2, 3, seed=7)
        counted = decision(1, 5, 1, -2, 3, seed=7, visits=[5, 12])
        counted_again = dict(decision(1, 6, 1, -2, 3, seed=8), visits=[7, 1])
        assert plain["rows"] == counted["rows"] and plain["num"] == counted["num"] and plain["decks"] == counted["decks"]
        assert plain["arows"] == counted["arows"] and plain["anum"] == counted["anum"]
        games = [dict(winner=1, finished=1, turns=12, stats=[0] * 8, decisions=[plain, counted, counted_again])]
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", games)
        s = S.load([self.tmp_path / "a.ls5"])
        self.assertEqual(list(s.label), [2, -2, -2])
        self.assertIsNone(s.visits[0])
        self.assertEqual(s.visits[1].tolist(), [5, 12])
        self.assertEqual(s.visits[2].tolist(), [7, 1])
        self.assertEqual(list(s.lengths()), [29, 29, 29])
        self.assertEqual(list(s.astart), [0, 2, 4, 6])
        a, b = int(s.start[0]), int(s.start[1])
        for column in ("card", "card2", "deck", "num"):
            self.assertTrue((getattr(s, column)[a:a + 29] == getattr(s, column)[b:b + 29]).all(), column)
        self.assertTrue((s.acard[0:2] == s.acard[2:4]).all())
        self.assertTrue((s.acard2[0:2] == s.acard2[2:4]).all())
        self.assertTrue((s.anum[0:2] == s.anum[2:4]).all())
        self.assertEqual(s.row_kinds()[b:b + 29].tolist(),
                         FIXED_KINDS_ROW + [7, 7, 7, 8, 9, 9, 13, 10, 10, 10, 10])

    def test_only_the_seats_asked_for(self):
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", two_games())
        s = S.load([self.tmp_path / "a.ls5"], seats=[2])
        self.assertEqual(list(s.seat), [2, 2])
        self.assertEqual(list(s.lengths()), [29, 29])
        self.assertEqual(list(s.astart), [0, 2, 4])
        rows = two_games()[0]["decisions"][2]                   # 两个数组按同样的决定切
        self.assertEqual(s.card[0:29].tolist(), [card for card, _ in rows["rows"]])
        self.assertEqual(s.acard[0:2].tolist(), [card for card, _ in rows["arows"]])
        self.assertEqual(s.game.tolist(), [0, 1])                # 局号不重排：还是文件里的记录号

    def test_the_run_summary_comes_from_the_trailer_and_a_cut_file_is_refused(self):
        games = two_games()
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", games,
                      run=dict(games_crashed=2, game_ms=5000, label_ms=4000))
        s = S.load([self.tmp_path / "a.ls5"])
        # two_games 的第二局 finished=0：write_samples 的默认没打完数把它数出来（=1）。
        self.assertEqual(s.run, [dict(games_unfinished=1, games_crashed=2, games=len(games),
                                      decisions=sum(len(g["decisions"]) for g in games), rollouts=0, rollout_crashed=0,
                                      rollout_unfinished=0, game_ms=5000, label_ms=4000)])
        raw = (self.tmp_path / "a.ls5").read_bytes()
        (self.tmp_path / "cut.ls5").write_bytes(raw[:-4])                    # 截在文件尾里
        with self.assertRaisesRegex(ValueError, "trailer"):
            S.load([self.tmp_path / "cut.ls5"])
        (self.tmp_path / "short.ls5").write_bytes(raw[:len(raw) - 44 - 30])  # 截在最后一个决定里：没有文件尾
        with self.assertRaisesRegex(ValueError, "layout"):
            S.load([self.tmp_path / "short.ls5"])

    def test_a_game_carries_its_seed_first_player_decks_and_trace(self):
        game = dict(two_games()[0], seed=4242, first=2, mine_deck="db69f7397791", their_deck="abc012345678", trace=[(3, 2), (17, 1)])
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", [game], ARCH)
        s = S.load([self.tmp_path / "a.ls5"])
        self.assertEqual((int(s.seed[0]), int(s.first[0]), s.my_deck[0], s.their_deck[0]), (4242, 2, "db69f7397791", "abc012345678"))
        self.assertEqual([tuple(pair) for pair in s.trace[0]], [(3, 2), (17, 1)])
        self.assertEqual(s.route_keys().tolist(), ["db69f7397791"])
        s.my_deck[0] = ""                                                # 不知道牌表号：按原型名分（我的原型是 0，Arch A）
        self.assertEqual(s.route_keys().tolist(), ["arch:Arch A"])

    def test_rollout_labels_read_back_and_void_ones_are_marked(self):
        good = dict(decision(1, 5, 1, 0, 3, 1), roll=(11, 3, 1, 0), roll_k=16)   # 15 个分格 + 1 个「都不是」 = K 16
        void = dict(decision(1, 6, 1, 1, 3, 2), roll=(0, 0, 3, 5))
        plain = decision(2, 7, 1, 0, 3, 3)
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", [dict(two_games()[0], decisions=[good, void, plain])])
        s = S.load([self.tmp_path / "a.ls5"])
        self.assertEqual(s.roll_k.tolist(), [16, 8, 0])
        self.assertEqual(s.roll_finish.tolist(), [11, 0, 0])
        self.assertEqual(s.label_valid().tolist(), [True, False, False])
        other = s.roll_k - s.roll_finish - s.roll_threat - s.roll_crash - s.roll_unfinished
        self.assertEqual(other.tolist(), [1, 0, 0])          # 「都不是」是减出来的

    def test_a_format_3_file_is_refused(self):
        path = self.tmp_path / "old.ls5"
        path.write_bytes(b"LSAMPLE3" + struct.pack("<i", 16) + b"the rest does not matter")
        with self.assertRaisesRegex(ValueError, "solostone-samples/3"):
            S.read(path)


@unittest.skipIf(torch is None, MISSING)
class VocabularyUnion(LeagueCase):
    """词表不同的两份样本按卡牌 ID 合到并集（引擎换了词表以后，两轮的样本天然是两套字典）：
    并集先第一份原序、别的文件多出来的 ID 接在后面；同一张卡在两份里落到同一个下标；原型词表同理，新原型的画像
    取自它自己那份文件；词表相同的组合不过查表，老缓存照用。"""

    def test_two_vocabularies_union_by_card_id(self):
        write_samples(self.tmp_path / "a.ls5", VOCAB, "a", two_games(), ARCH)
        other = [VOCAB[3], "EXTRA_CARD", VOCAB[0], VOCAB[1], VOCAB[2]] + VOCAB[4:]      # 重排 + 添一张新的
        other_arch = dict(names=["Arch B", "Arch A", "Arch C", "Arch New"],
                          classes=["Warlock", "Warlock", "Mage", "Priest"],
                          shares=[3000, 5000, 2000, 900], profiles=ARCH["profiles"] + [[7] * 52])
        write_samples(self.tmp_path / "b.ls5", other, "b", two_games(), other_arch)
        rows_a = S.measure(self.tmp_path / "a.ls5")["rows"]
        s = S.load([self.tmp_path / "a.ls5", self.tmp_path / "b.ls5"])
        self.assertEqual(s.vocab, VOCAB + ["EXTRA_CARD"])               # 并集：第一份原序，EXTRA_CARD 接在后面
        self.assertEqual(s.arch_names, ARCH["names"] + ["Arch New"])
        self.assertEqual([int(x) for x in s.arch_profiles[-1]], [7] * 52)
        # 换算按各份文件自己的字典：每一行的值 = 它那份文件给的卡 ID 在并集里的位置。
        a_alone, b_alone = S.load([self.tmp_path / "a.ls5"]), S.load([self.tmp_path / "b.ls5"])
        pos = {cid: i for i, cid in enumerate(s.vocab)}
        for j in (0, 1, rows_a // 2):
            self.assertEqual(int(s.card[j]), pos[VOCAB[int(a_alone.card[j])]])
            self.assertEqual(int(s.card[rows_a + j]), pos[other[int(b_alone.card[j])]])
        # 原型也按各份文件自己的字典换算：行上的值 = 它那份文件的原型名在并集里的位置（三名换序时集合相等分不出，按行查）。
        for j in (0, 1, rows_a // 2):
            if int(a_alone.deck[j]) >= 0:
                self.assertEqual(int(s.deck[j]), pos[ARCH["names"][int(a_alone.deck[j])]])
            if int(b_alone.deck[j]) >= 0:
                self.assertEqual(int(s.deck[rows_a + j]), pos[other_arch["names"][int(b_alone.deck[j])]])

    def test_a_superset_vocabulary_keeps_the_rows_aligned(self):
        """第二份的词表是第一份的超集（同一批 ID 多了几张新卡）：原有行的下标不动，两份同一局逐行相等。"""
        write_samples(self.tmp_path / "a.ls5", VOCAB, "a", two_games(), ARCH)
        write_samples(self.tmp_path / "b.ls5", VOCAB + ["EXTRA_CARD"], "b", two_games(), ARCH)
        a_rows = S.measure(self.tmp_path / "a.ls5")["rows"]
        a_arows = S.measure(self.tmp_path / "a.ls5")["arows"]
        s = S.load([self.tmp_path / "a.ls5", self.tmp_path / "b.ls5"])
        self.assertEqual(s.vocab, VOCAB + ["EXTRA_CARD"])
        np.testing.assert_array_equal(s.card[:a_rows], s.card[a_rows:2 * a_rows])
        np.testing.assert_array_equal(s.acard[:a_arows], s.acard[a_arows:2 * a_arows])
        np.testing.assert_array_equal(s.num[:a_rows], s.num[a_rows:2 * a_rows])


@unittest.skipIf(torch is None, MISSING)
class TargetsAndBatches(LeagueCase):
    """标签不进输入张量；没有标签的决定不进对应那一项（12-16 第 7 节、12-17 第 9 节）。"""

    def setUp(self):
        super().setUp()
        self.s = synthetic(40)
        self.kinds = self.s.row_kinds()
        self.routes = routes_for(self.s)
        self.t = T.targets(self.s, self.routes)

    def test_targets_carry_each_head_s_label_and_its_mask(self):
        s, t = self.s, self.t
        self.assertEqual(t.outcome[:10].tolist(), [1.0, 0.0] * 5)                 # 决定 d 属于局 d % 10：偶数局赢、奇数局输
        self.assertTrue(t.has_outcome.all())
        labelled = np.nonzero(s.roll_k > 0)[0]                                    # 1、6、11、21、26、31 号（16、36 是换牌）
        self.assertEqual(labelled.tolist(), [1, 6, 11, 21, 26, 31])
        self.assertEqual(t.win_now[labelled].tolist(), [1.0, 0.0, 1.0, 1.0, 0.0, 1.0])   # 终结、威胁，交替
        self.assertEqual(t.lose_soon[labelled].tolist(), [0.0, 1.0, 0.0, 0.0, 1.0, 0.0])
        self.assertTrue((t.has_roll == (s.roll_k > 0)).all())
        self.assertEqual(t.has_route[:6].tolist(), [True, False] * 3)            # 路线只在赢了的局上
        self.assertEqual(set(t.route_class[t.has_route].tolist()), {0, 1})
        self.assertTrue((t.route_class[t.has_route] == self.routes.label(s)[s.game[t.has_route]]).all())
        self.assertEqual(t.belief_row[:6].tolist(), [0, 1, 2, 0, 1, 2])          # 对方是原型「局号 % 3」：答案就是候选里的那一行
        self.assertTrue(t.has_belief.all())

    def test_a_void_rollout_label_and_an_unseen_archetype_give_no_label(self):
        s = self.s
        s.roll_crash[1] = 9                                              # 终结那个决定：崩了的过半，作废
        s.deck[1 * 20 + S.CANDIDATE_START:1 * 20 + S.CANDIDATE_START + 8] = 0   # 决定 1（局 1，对方是原型 1）：候选行全是原型 0
        t = T.targets(s, self.routes)
        self.assertFalse(t.has_roll[1])
        self.assertEqual((t.win_now[1], t.lose_soon[1]), (0.0, 0.0))
        self.assertFalse(t.has_belief[1])
        self.assertEqual(t.belief_row[1], 0)

    def test_the_inputs_are_only_the_thirteen_named_tensors(self):
        with small_rows():
            batch = T.Batch(self.s, self.kinds, np.array([1, 4]), CPU, self.t)
        self.assertEqual(set(batch.tensors), set(INPUTS))
        self.assertEqual(len(INPUTS), 13)
        for key in ("label", "outcome", "win_now", "route", "belief"):
            self.assertNotIn(key, batch.tensors)

    def test_decisions_without_a_label_do_not_join_their_head_s_loss(self):
        """把这些决定的标签列改成任意值，损失的值不变：没打完的局的价值、没标的往后模拟、输了的局的路线、对方原型不在候选里的信念。"""
        s = self.s
        s.finished[3] = 0                                                # 3 号局没打完：它的决定没有价值标签
        s.deck[1 * 20 + S.CANDIDATE_START:1 * 20 + S.CANDIDATE_START + 8] = 0
        t = T.targets(s, self.routes)
        moved = copy.deepcopy(t)
        moved.outcome[~t.has_outcome] = 1.0 - t.outcome[~t.has_outcome]
        moved.win_now[~t.has_roll] = 1.0 - t.win_now[~t.has_roll]
        moved.lose_soon[~t.has_roll] = 1.0 - t.lose_soon[~t.has_roll]
        moved.route_class[~t.has_route] = (t.route_class[~t.has_route] + 1) % 2
        moved.belief_row[~t.has_belief] = (t.belief_row[~t.has_belief] + 3) % 8
        for name in ("has_outcome", "has_roll", "has_route", "has_belief"):
            self.assertFalse(getattr(t, name).all(), name)               # 每一种都有没有标签的决定
        torch.manual_seed(3)
        model = small_model()
        with small_rows():
            before = T.loss_of(model, T.Batch(s, self.kinds, np.arange(40), CPU, t), T.DEFAULT_WEIGHTS)[0]
            after = T.loss_of(model, T.Batch(s, self.kinds, np.arange(40), CPU, moved), T.DEFAULT_WEIGHTS)[0]
        self.assertAlmostEqual(float(before.detach()), float(after.detach()), places=5)

    def test_decisions_without_an_answer_do_not_join_the_policy_loss(self):
        s = self.s
        s.label[1] = -1
        s.label[5] = -1
        t = T.targets(s, self.routes)
        torch.manual_seed(4)
        model = small_model()
        answered = np.array([d for d in range(40) if d not in (1, 5)])
        with small_rows():
            whole = T.loss_of(model, T.Batch(s, self.kinds, np.arange(40), CPU, t), {"policy": 1.0})[1]["policy"]
            alone = T.loss_of(model, T.Batch(s, self.kinds, answered, CPU, t), {"policy": 1.0})[1]["policy"]
            row = T.agreement_rows(np.full((40, 8), -1.0e9), s, np.arange(40), s.label >= 0)
        # 没答案的在不在批里，策略的损失都一样：批形状不同（40 行对 38 行）时 GEMM 的累加次序不同，float32 下差到 1 个 ulp
        # （量到 1.2e-7），所以比到小数 5 位，和上面那条一样。
        self.assertAlmostEqual(float(whole), float(alone), places=5)
        self.assertEqual(row["decisions"], 38)                           # 40 个里去掉 2 个没答案的
        self.assertTrue(math.isnan(T.agreement_rows(np.zeros((0, 3)), s, np.array([], dtype=np.int64), [])["agreement"]))

    def test_a_keep_mask_is_never_read_as_an_action_index(self):
        """换牌的答案是留牌的位掩码（0b101 = 5），不是动作的下标：一批的动作列不到 6 个时它也不进策略的 gather。"""
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", two_games(), ARCH)
        s = S.load([self.tmp_path / "a.ls5"])
        kinds, t = s.row_kinds(), T.targets(s)
        torch.manual_seed(10)
        model = small_model("v1")
        with small_rows(40, 8):
            idx = T.usable(s)
            self.assertEqual((int(s.kind[idx[0]]), int(s.label[idx[0]])), (0, 0b101))
            batch = T.Batch(s, kinds, idx, CPU, t)
            self.assertEqual(batch.tensors["a_card"].shape[1], 2)            # 这一批最多 2 个动作：掩码 5 越界
            whole = T.loss_of(model, batch, {"policy": 1.0})[1]["policy"]
            plain = T.loss_of(model, T.Batch(s, kinds, idx[1:], CPU, t), {"policy": 1.0})[1]["policy"]
        self.assertEqual(float(whole), float(plain))

    def test_the_belief_label_is_not_in_the_inputs_and_does_move_the_loss(self):
        s = self.s
        other = copy.copy(s)
        other.their_arch = s.their_arch.copy()
        other.their_arch[:] = (s.their_arch + 1) % 3                     # 对方的原型换了：标签变，输入不变
        t, moved = T.targets(s, self.routes), T.targets(other, self.routes)
        self.assertFalse((t.belief_row == moved.belief_row).all())
        torch.manual_seed(5)
        model = small_model()
        with small_rows():
            b1, b2 = T.Batch(s, self.kinds, np.arange(40), CPU, t), T.Batch(other, self.kinds, np.arange(40), CPU, moved)
            for key in b1.tensors:
                self.assertTrue(torch.equal(b1.tensors[key], b2.tensors[key]), key)
            first = T.loss_of(model, b1, {"belief": 1.0})[1]["belief"]
            second = T.loss_of(model, b2, {"belief": 1.0})[1]["belief"]
        self.assertNotEqual(float(first), float(second))

    def test_a_visit_count_answer_is_the_same_distribution_as_an_index(self):
        """策略头的损失是交叉熵，目标是答案的分布：下标是「其中一个动作占 1」，访问次数按总数归一，同一个损失管两种来源。"""
        s = self.s
        counted = copy.deepcopy(self.t)
        s2 = copy.copy(s)
        s2.label, s2.visits = s.label.copy(), s.visits.copy()
        s2.label[1], s2.visits[1] = -2, np.array([1, 3, 0], dtype=np.int32)   # 决定 1（3 个动作）：25% 在第 0 个、75% 在第 1 个
        torch.manual_seed(6)
        model = small_model("v1")
        with small_rows(), torch.no_grad():
            out = dict(zip(model.output_names, model(**T.Batch(s2, self.kinds, np.array([1]), CPU, counted).tensors)))
            scores = torch.log_softmax(out["logits"], dim=1)[0]
            from_visits = T.loss_of(model, T.Batch(s2, self.kinds, np.array([1]), CPU, counted), {"policy": 1.0})[1]["policy"]
        self.assertAlmostEqual(from_visits, 0.25 * float(-scores[0]) + 0.75 * float(-scores[1]), places=5)
        self.assertNotAlmostEqual(from_visits, float(-scores[1]), places=4)

    def test_a_batch_pads_to_its_longest_decision_and_marks_the_action_rows(self):
        s = self.s
        with small_rows(40, 8):
            batch = T.Batch(s, self.kinds, np.array([1, 4]), CPU, self.t)
            self.assertEqual((tuple(batch.tensors["card"].shape), tuple(batch.tensors["a_card"].shape)), ((2, 28), (2, 3)))
            self.assertEqual(tuple(batch.tensors["deck_num"].shape), (2, 9, S.PROFILE_LEN))
            full = T.Batch(s, self.kinds, np.array([1, 4]), CPU, self.t, trim=False)
            self.assertEqual((tuple(full.tensors["card"].shape), tuple(full.tensors["a_card"].shape)), ((2, 40), (2, 8)))   # 对拍 ONNX 用满形状
        self.assertEqual(batch.tensors["card"][1, 20:].tolist(), [-1] * 8)        # 决定只有 20 行，补到 28（换牌头要读手牌 10 行）
        self.assertEqual(batch.tensors["valid"][1].sum().item(), 20)
        self.assertEqual(batch.tensors["num"][1, 20:].abs().sum().item(), 0)
        self.assertEqual(batch.tensors["a_card"][1].tolist(), [-1, -1, -1])        # 决定 4 是换牌，没有动作
        self.assertEqual(batch.tensors["a_valid"][0].sum().item(), 3.0)
        self.assertEqual(batch.tensors["is_action"][0].nonzero().flatten().tolist(), [0, 1, 2])
        self.assertEqual(batch.tensors["is_action"][1].nonzero().flatten().tolist(), [])
        self.assertEqual(batch.tensors["kind"][1, :20].tolist(), FIXED_KINDS_ROW + [7, 13])
        # 候选八行（10–17）带着原型序号 0、1、2、0、…，我的卡组行（9）是自己的原型（局号 4 % 3）；其余行是 -1
        self.assertEqual(batch.tensors["deck"][1, 9:18].tolist(), [1, 0, 1, 2, 0, 1, 2, 0, 1])
        self.assertEqual(tuple(batch.action_mask.shape), (2, 3))    # 掩码只有动作段：logits 与动作行一一对齐
        self.assertEqual(batch.label.tolist(), [1, 1])              # 决定 1 的对的动作在位置 1；决定 4 的手牌卡 4 是偶数，留
        self.assertEqual(batch.belief.tolist(), [1, 1])              # 局 1 和局 4 的对方都是原型 1
        self.assertEqual(batch.has_route.tolist(), [False, True])    # 局 1 输了：没有路线标签；局 4 赢了

    def test_deck_num_carries_my_profile_and_the_candidate_profiles(self):
        s = self.s
        with small_rows():
            batch = T.Batch(s, self.kinds, np.array([1, 4]), CPU, self.t)
        deck_num, deck_valid = batch.tensors["deck_num"], batch.tensors["deck_valid"]
        self.assertEqual(deck_num[0, 0].tolist(), s.mine_profile[1].astype(np.float32).tolist())   # 第 0 份是我的画像
        self.assertEqual(deck_valid[0, 0].item(), 1.0)
        for j, deck in enumerate([0, 1, 2, 0, 1, 2, 0, 1]):                                     # 1–8 份按候选行次序
            self.assertEqual(deck_num[0, 1 + j].tolist(), s.arch_profiles[int(deck)].astype(np.float32).tolist(), j)
            self.assertEqual(deck_valid[0, 1 + j].item(), 1.0)
        s.deck[4 * 20 + S.CANDIDATE_START + 1] = -1             # 决定 4 的候选第 1 行没有原型
        with small_rows():
            batch = T.Batch(s, self.kinds, np.array([4]), CPU, self.t)
        self.assertEqual(batch.tensors["deck_num"][0, 2].abs().sum().item(), 0.0)                  # 那一份是 0
        self.assertEqual(batch.tensors["deck_valid"][0, 2].item(), 0.0)
        self.assertEqual(batch.tensors["deck_valid"][0, 0].item(), 1.0)                            # 我的画像永远有效
        self.assertEqual(batch.tensors["deck_num"][0, 0].tolist(), s.mine_profile[4].astype(np.float32).tolist())

    def test_a_candidate_row_without_an_archetype_is_masked_out(self):
        s = self.s
        for offset in range(S.CANDIDATE_START, S.CANDIDATE_START + 8):     # 候选行没有原型：valid 是 0，网络不读
            s.deck[offset::20] = -1
        with small_rows():
            batch = T.Batch(s, self.kinds, np.array([0]), CPU, self.t)
            self.assertEqual(batch.tensors["valid"][0, S.CANDIDATE_START:S.CANDIDATE_START + 8].tolist(), [0.0] * 8)
            self.assertEqual(batch.tensors["valid"][0].sum().item(), 12.0)
            s.deck[S.OWN_DECK_ROW::20] = -1                                    # 我的卡组行没有原型也照读
            batch = T.Batch(s, self.kinds, np.array([0]), CPU, self.t)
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
            self.assertEqual(T.usable(s).tolist(), [])                     # 普通决定没有动作：不进

    def test_line_stats_are_one_seats_and_say_who_won(self):
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", two_games())
        s = S.load([self.tmp_path / "a.ls5"])
        self.assertEqual(T.seat_games(s, 1).tolist(), [0])                  # 第二局只有二号位做过决定
        self.assertEqual(T.seat_games(s, 2).tolist(), [0, 1])
        first = T.line_stats(s, np.array([0]), 1)
        self.assertEqual((first["games"], first["finished"], first["won"]), (1, 1, 1.0))
        self.assertEqual((first["BE_017 on the board"], first["saw the sword"], first["activations per game"]), (1.0, 1.0, 2.0))
        self.assertEqual(T.line_stats(s, np.array([0]), 2)["won"], 0.0)
        self.assertTrue(math.isnan(T.line_stats(s, np.array([1]), 1)["won"]))     # 没打完的不算
        self.assertEqual(T.line_stats(s, np.array([], dtype=np.int64), 1), {"games": 0})
        self.assertIsNone(T.line_stats(s, np.array([0]), 1)["fell back"])     # 老师不报胜率，就不量
        s.value[1] = 0.5                                                    # 一号位这一局两个决定里一个没报：退回了
        self.assertAlmostEqual(T.line_stats(s, np.array([0]), 1)["fell back"], 0.5)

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


@unittest.skipIf(torch is None, MISSING)
class SampleWeights(LeagueCase):
    """样本权重（tracker 2.3 定界：发现池残差偏斜的训练侧补偿，不进引擎）：动作行里带未实现卡的决定降权，
    实现判定吃 implemented-dump.tsv 的二值 implemented 列；开关不开（不给权重数组）时损失一个数字都不变。"""

    def setUp(self):
        super().setUp()
        self.s = synthetic(40)
        self.kinds = self.s.row_kinds()

    def dump(self, **overrides):
        """覆盖 SVOCAB 全词表的临时 dump（id/implemented 二值列），overrides 把个别卡的 implemented 换掉。"""
        lines = ["id\timplemented\tset\ttype\tcollectible"]
        for card in SVOCAB:
            lines.append(f"{card}\t{overrides.get(card, 1)}\tTEST\tMINION\t1")
        path = self.tmp_path / "implemented-dump.tsv"
        path.write_text("\n".join(lines) + "\n", encoding="utf-8")
        return path

    def test_the_switch_off_leaves_every_number_alone(self):
        """不给权重和给全 1 的权重，七个头的总损失相同：开关不开走的是同一条旧路径。"""
        torch.manual_seed(7)
        model = small_model()
        with small_rows():
            t = T.targets(self.s)
            without = T.loss_of(model, T.Batch(self.s, self.kinds, np.arange(40), CPU, t), T.DEFAULT_WEIGHTS)[0]
            with_ones = T.loss_of(model, T.Batch(self.s, self.kinds, np.arange(40), CPU, t, weights=np.ones(40, np.float32)),
                                  T.DEFAULT_WEIGHTS)[0]
        self.assertAlmostEqual(float(without.detach()), float(with_ones.detach()), places=5)

    def test_the_weight_is_a_per_decision_multiplier_in_the_loss(self):
        """一批两个决定、权重 0.25 和 1：加权损失等于 (0.25·单独损失 + 单独损失) / 1.25——分子分母同乘的加权平均。
        策略头（每决定的交叉熵）和价值头（掩码平均）两条路都要对。7 和 9 都是普通决定、都有答案。"""
        torch.manual_seed(8)
        model = small_model()
        with small_rows():
            t = T.targets(self.s)

            def head_loss(idx, weights=None, head="policy"):
                batch = T.Batch(self.s, self.kinds, np.asarray(idx), CPU, t, weights=weights)
                return float(T.loss_of(model, batch, {head: 1.0})[1][head])

            per_decision = np.ones(40, dtype=np.float32)     # Batch 的 weights 照样本数组同一空间：按决定号取
            per_decision[7] = 0.25
            for head in ("policy", "value"):
                alone = [head_loss([d], head=head) for d in (7, 9)]
                mixed = head_loss([7, 9], weights=per_decision, head=head)
                self.assertAlmostEqual(mixed, (0.25 * alone[0] + alone[1]) / 1.25, places=5, msg=head)

    def test_decisions_carrying_an_unimplemented_card_are_lowered(self):
        weights = B.sample_weights(self.s, 0.5, self.dump())
        self.assertTrue((weights == 1.0).all())                      # 全实现的词表：一个决定都不降
        weights = B.sample_weights(self.s, 0.5, self.dump(**{"SYN_07": 0}))
        lowered = set(np.nonzero(weights != 1.0)[0].tolist())
        # SYN_07 只出现在普通决定 7、17、27、37 的正确动作行上（其余动作行的卡是 11）；换牌决定没有动作行，永远不降。
        self.assertEqual(lowered, {7, 17, 27, 37})
        self.assertTrue((weights[list(lowered)] == 0.5).all())

    def test_a_missing_dump_or_an_unknown_id_or_a_non_binary_cell_is_loud(self):
        """dump 文件不在、implemented 列不是 0/1、样本里的卡 ID 不在 dump 里：都响亮报错并给重建命令，没有近似回退。"""
        with self.assertRaises(ValueError) as caught:
            B.sample_weights(self.s, 0.5, self.tmp_path / "absent.tsv")
        self.assertIn("SOLOSTONE_DUMP_IMPLEMENTED", str(caught.exception))
        with self.assertRaises(ValueError) as caught:
            B.sample_weights(self.s, 0.5, self.dump(**{"SYN_07": 2}))
        self.assertIn("binary", str(caught.exception))
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", two_games(), ARCH)
        s = S.load([self.tmp_path / "a.ls5"])
        present = sorted({VOCAB[i] for i in s.acard[s.acard >= 0].tolist()})
        partial = self.tmp_path / "partial.tsv"
        rows = ["id\timplemented\tset\ttype\tcollectible"] + [f"{card}\t1\tTEST\tMINION\t1" for card in VOCAB if card != present[0]]
        partial.write_text("\n".join(rows) + "\n", encoding="utf-8")
        with self.assertRaises(ValueError) as caught:
            B.sample_weights(s, 0.5, partial)
        self.assertIn(present[0], str(caught.exception))             # 报的正是缺的那一个
        self.assertIn("rebuild", str(caught.exception))
        full = self.tmp_path / "full.tsv"
        rows = ["id\timplemented\tset\ttype\tcollectible"] + [f"{card}\t1\tTEST\tMINION\t1" for card in VOCAB]
        full.write_text("\n".join(rows) + "\n", encoding="utf-8")
        self.assertTrue((B.sample_weights(s, 0.5, full) == 1.0).all())

    def test_exposure_reports_and_an_absent_dump_returns_none(self):
        self.assertEqual(B.unimplemented_exposure(self.s, self.dump()), 0)          # 全实现词表：敞口 0
        self.assertEqual(B.unimplemented_exposure(self.s, self.dump(**{"SYN_07": 0})), 4)
        self.assertIsNone(B.unimplemented_exposure(self.s, self.tmp_path / "absent.tsv"))

    def test_unfinished_records_decisions_are_lowered(self):
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", two_games(), ARCH)
        s = S.load([self.tmp_path / "a.ls5"])
        weights = B.unfinished_weights(s, 0.25)
        hold = s.finished[s.game] == 0
        self.assertEqual(int(hold.sum()), 1)                          # 两局里一局没打完（fixture 的第二局）
        self.assertTrue((weights[hold] == 0.25).all() and (weights[~hold] == 1.0).all())

    def test_iterate_carries_the_weights_into_every_batch(self):
        weights = B.sample_weights(self.s, 0.5, self.dump(**{"SYN_07": 0}))
        for batch in B.iterate(self.s, self.kinds, np.arange(40), 16, CPU, weights=weights):
            self.assertTrue(torch.equal(batch.sample_weight, torch.from_numpy(weights[batch.idx])))
        self.assertIsNone(next(iter(B.iterate(self.s, self.kinds, np.arange(40), 16, CPU))).sample_weight)


@unittest.skipIf(torch is None, MISSING)
class HoldoutSplit(LeagueCase):
    """留出按种子切：一条规则（holdout_mask），同一个种子的所有记录在同一边，两边的种子不相交，换个读的次序也不变。"""

    def write(self):
        records = seeded_records(40)
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard1", records[0::2], ARCH)
        write_samples(self.tmp_path / "b.ls5", VOCAB, "shard2", records[1::2], ARCH)
        return records

    def test_the_rule_is_a_remainder_and_the_default_is_every_tenth_seed(self):
        self.assertEqual(T.split_rule(0.1), (10, 1))
        self.assertEqual(T.split_rule(0.125), (8, 1))
        self.assertEqual(T.split_rule(0.2), (5, 1))
        self.assertEqual(T.split_rule(0.75), (4, 3))
        self.assertEqual(T.holdout_mask(np.array([1, 10, 11, 20, 7]), 10, 1, rule="mod").tolist(),
                         [False, True, False, True, False])
        with self.assertRaises(ValueError):
            T.split_rule(1.0)

    def test_the_hash_rule_does_not_collapse_onto_one_first_player(self):
        # 模拟器连号发种子、先手按局号奇偶交替：种子号直接 mod 会把留出全撞在同一侧先手上
        # （外审坐实），哈希规则必须在两侧先手都留出。
        seeds = np.arange(294000, 294100)                     # 局号 1..100，奇局先手 1 偶局先手 2
        hold = T.holdout_mask(seeds, *T.split_rule(0.1), rule="hash")
        held_firsts = {(int((seed - 294000 + 1)) % 2) for seed in seeds[hold]}
        self.assertTrue(hold.any(), "哈希留出空")
        self.assertEqual(len(held_firsts), 2, f"留出只落在先手一侧：{held_firsts}")
        near = {int(x) for x in seeds[hold]}
        self.assertEqual(len(near), int(hold.sum()))          # 留出的种子各不相同

    def test_the_hash_rule_keeps_a_seed_on_one_side(self):
        seeds = np.array([294000, 294000, 294007, 294007, 294013])
        hold = T.holdout_mask(seeds, 10, 1, rule="hash")
        for seed in np.unique(seeds):
            self.assertEqual(len(set(hold[seeds == seed].tolist())), 1, seed)   # 同一种子的记录在同一边
        self.assertTrue(hold.any() and (~hold).any())
        again = T.holdout_mask(seeds, 10, 1, rule="hash")
        self.assertTrue((hold == again).all())                # 同一种子重读同一边（无状态、确定性）

    def test_no_seed_straddles_the_split(self):
        self.write()
        s = S.load([self.tmp_path / "a.ls5", self.tmp_path / "b.ls5"])
        self.assertEqual(len(np.unique(s.seed)), 20)                    # 一个种子两份记录
        hold = T.holdout_mask(s.seed, *T.split_rule(0.1), rule="mod")
        self.assertTrue(hold.any() and (~hold).any())
        for seed in np.unique(s.seed):
            self.assertEqual(len(set(hold[s.seed == seed].tolist())), 1, seed)   # 同一种子的记录在同一边
        self.assertTrue(set(s.seed[hold].tolist()).isdisjoint(set(s.seed[~hold].tolist())))
        self.assertEqual(hold.sum(), 4)                                   # 1000、1010 各两份

    def test_the_split_is_the_same_whatever_order_the_files_are_read_in(self):
        self.write()
        forward = S.load([self.tmp_path / "a.ls5", self.tmp_path / "b.ls5"])
        backward = S.load([self.tmp_path / "b.ls5", self.tmp_path / "a.ls5"])
        rule = T.split_rule(0.1)
        held = [T.holdout_mask(s.seed, *rule, rule="mod") for s in (forward, backward)]
        self.assertEqual(sorted(forward.seed[held[0]].tolist()), sorted(backward.seed[held[1]].tolist()))
        self.assertEqual(sorted(backward.seed[held[1]].tolist()), [1000, 1000, 1010, 1010])
        self.assertEqual({(int(a), int(b)) for a, b in zip(backward.seed[held[1]], backward.first[held[1]])},
                         {(1000, 1), (1010, 1)})                         # 同一个种子的两份记录先手相同


@unittest.skipIf(torch is None, MISSING)
class Checkpoints(LeagueCase):
    """检查点按卡牌 ID、原型名对齐：老卡逐个相同，新卡是小初值行、seen 0，离开词表的行留在 carried 里；
    训练过的头名、切分规则和路线聚类都在检查点里。"""

    def checkpoint(self, vocab, arch_names, heads=("value", "policy", "keep", "win_now", "lose_soon", "route", "belief"), **extra):
        torch.manual_seed(5)
        model = Net(len(vocab), dim=8, heads=2, layers=1, decks=max(1, len(arch_names)), head_set=heads)
        with torch.no_grad():
            model.card.weight[0].fill_(0.5)                     # 一眼认得出的行
            model.deck.weight[0].fill_(-0.5)
            model.seen[2] = 1.0
        path = self.tmp_path / "c.pt"
        T.save_model(model, path, vocab, arch_names, **extra)
        return model, path

    @staticmethod
    def feeds(deck_at):
        """一份输入：每行的原型序号都是 deck_at（「Arch A」在老表是 0、新表是 1），第 1 份画像给第一个候选行。"""
        rows, acts = T.STATE_ROWS, T.ACTION_ROWS
        return dict(card=torch.zeros(1, rows, dtype=torch.int64), card2=torch.zeros(1, rows, dtype=torch.int64),
                    deck=torch.full((1, rows), deck_at, dtype=torch.int64), num=torch.zeros(1, rows, S.WIDTH),
                    kind=torch.zeros(1, rows, dtype=torch.int64), valid=torch.ones(1, rows),
                    a_card=torch.zeros(1, acts, dtype=torch.int64), a_card2=torch.zeros(1, acts, dtype=torch.int64),
                    a_num=torch.zeros(1, acts, S.WIDTH), a_valid=torch.ones(1, acts), is_action=torch.ones(1, acts),
                    deck_num=torch.zeros(1, 9, S.PROFILE_LEN), deck_valid=torch.tensor([[1.0, 1.0] + [0.0] * 7]))

    def test_a_checkpoint_aligns_by_card_id_when_the_vocabulary_grows(self):
        old_vocab, old_arch = VOCAB[:8], ARCH["names"][:2]
        saved, path = self.checkpoint(old_vocab, old_arch)
        new_vocab = old_vocab + ["NEW_A", "NEW_B", "NEW_C"]
        loaded = T.load_model(path, CPU, card_ids=new_vocab, arch_names=["Arch B", "Arch A", "Arch C"])
        for j in range(8):                                            # 老卡逐个相同
            self.assertTrue(torch.equal(loaded.card.weight[j], saved.card.weight[j]), j)
        self.assertTrue(torch.equal(loaded.seen[:8], saved.seen))     # seen 按卡跟着走
        self.assertLess(float(loaded.card.weight[8:11].detach().abs().max()), 0.1)   # 新卡是小初值行
        self.assertEqual(loaded.seen[8:].tolist(), [0.0, 0.0, 0.0])
        # 原型按名字：「Arch B」拿老表的第 1 行，「Arch A」拿第 0 行，新原型是新初值
        self.assertTrue(torch.equal(loaded.deck.weight[0], saved.deck.weight[1]))
        self.assertTrue(torch.equal(loaded.deck.weight[1], saved.deck.weight[0]))
        self.assertFalse(torch.equal(loaded.deck.weight[2], saved.deck.weight[0]))
        self.assertFalse(torch.equal(loaded.deck.weight[2], saved.deck.weight[1]))
        # 其余张量原样进来：同一个局面（原型按名字对上），两个模型的每个输出一样。
        with torch.no_grad():
            mine = dict(zip(loaded.output_names, loaded(**self.feeds(1))))
            theirs = dict(zip(saved.output_names, saved(**self.feeds(0))))
        self.assertEqual(loaded.output_names, OUTPUTS)
        for name in loaded.output_names:
            self.assertTrue(torch.allclose(mine[name], theirs[name], atol=1e-6), name)
        self.assertEqual((loaded.carried, loaded.carried_arch), ({}, {}))

    def test_a_shrunk_vocabulary_drops_what_is_gone_and_carries_the_rows(self):
        saved, path = self.checkpoint(VOCAB[:8], ARCH["names"])
        loaded = T.load_model(path, CPU, card_ids=VOCAB[:4], arch_names=ARCH["names"][:1])
        self.assertEqual(sorted(loaded.carried), sorted(VOCAB[4:8]))
        for j, cid in enumerate(VOCAB[4:8]):
            self.assertTrue(torch.equal(loaded.carried[cid], saved.card.weight[4 + j]), cid)
        for j in range(4):                                            # 留下的四行照旧
            self.assertTrue(torch.equal(loaded.card.weight[j], saved.card.weight[j]), j)
        self.assertEqual(sorted(loaded.carried_arch), ["Arch B", "Arch C"])
        self.assertTrue(torch.equal(loaded.carried_arch["Arch B"], saved.deck.weight[1]))
        self.assertTrue(torch.equal(loaded.carried_arch["Arch C"], saved.deck.weight[2]))
        self.assertEqual((loaded.vocab, loaded.deck.num_embeddings), (4, 2))

    def test_without_a_vocabulary_a_checkpoint_reads_as_it_was_saved(self):
        saved, path = self.checkpoint(VOCAB[:8], ARCH["names"])
        loaded = T.load_model(path, CPU)
        for key, value in saved.state_dict().items():
            self.assertTrue(torch.equal(loaded.state_dict()[key], value), key)
        self.assertEqual(loaded.output_names, OUTPUTS)
        with self.assertRaisesRegex(ValueError, "archetype names differ"):
            T.load_model(path, CPU, arch_names=ARCH["names"][:2])

    def test_a_checkpoint_without_card_ids_is_refused(self):
        _, path = self.checkpoint(VOCAB[:8], [])
        state = torch.load(path, weights_only=False)
        del state["card_ids"]
        torch.save(state, path)
        with self.assertRaisesRegex(ValueError, "card IDs"):
            T.load_model(path, CPU, card_ids=VOCAB[:8])

    def test_a_checkpoint_from_before_the_pointer_network_is_refused(self):
        """2b 时代的检查点没有 route_classes：装载时报清楚，不错着读。"""
        _, path = self.checkpoint(VOCAB[:8], [])
        state = torch.load(path, weights_only=False)
        del state["route_classes"]
        torch.save(state, path)
        with self.assertRaisesRegex(ValueError, "route_classes"):
            T.load_model(path, CPU, card_ids=VOCAB[:8])

    def test_a_checkpoint_remembers_which_heads_were_trained_and_the_split_and_the_routes(self):
        s = synthetic(20)
        routes = routes_for(s)
        _, path = self.checkpoint(VOCAB, ARCH["names"], heads=("value", "belief"), split={"mod": 10, "below": 1},
                                  route=routes.to_json(s.vocab), weights={"value": 1.0, "belief": 0.5})
        saved = T.read_checkpoint(path)
        self.assertEqual(saved["trained"], ["belief", "value"])
        self.assertEqual(saved["head_set"], "belief+value")
        self.assertEqual((saved["split"]["mod"], saved["split"]["below"]), (10, 1))
        self.assertEqual(saved["route_classes"], M.ROUTE_CLASSES)
        self.assertEqual(saved["route"]["decks"]["deck-A"]["cards"], [SVOCAB[3], SVOCAB[5]])
        loaded = T.load_model(path, CPU, card_ids=VOCAB, arch_names=ARCH["names"])
        self.assertEqual(loaded.output_names, ("value", "belief", "unseen"))
        self.assertEqual(T.load_model(path, CPU, card_ids=VOCAB, arch_names=ARCH["names"], heads=("value",)).output_names,
                         ("value", "unseen"))
        with self.assertRaisesRegex(ValueError, "unknown heads"):
            loaded.set_heads(("value", "nope"))
        back = S.Routes.from_json(saved["route"], SVOCAB + ["LATER"])
        self.assertTrue((back.label(s) == routes.label(s)).all())


@unittest.skipIf(torch is None, MISSING)
class TwoHotValueHead(LeagueCase):
    """round-6 件②：value 头的分布化（two-hot CE）。损失方向、旧标量检查点的迁移手术（探针收留 / 降级两条路）、
    旗标关着时导出与输出和过去逐位一致。"""

    def legacy_checkpoint(self, name, bias, weight_zero=True):
        """round-6 之前的检查点：标量 value 尾层（bins=1），尾层权重清零、bias 定成 bias——每个决定的 z 恒等于 bias，
        旧 value = σ(bias) 恒定，迁移探针的 |Δ| 可以手算。存盘后删掉 value_bins 键，就是旧检查点的样子。"""
        torch.manual_seed(5)
        model = Net(len(VOCAB[:8]), dim=8, heads=2, layers=1, decks=len(ARCH["names"]), value_bins=1)
        with torch.no_grad():
            if weight_zero:
                model.value[-1].weight.zero_()
            model.value[-1].bias.fill_(bias)
        path = self.tmp_path / name
        T.save_model(model, path, VOCAB[:8], ARCH["names"])
        saved = torch.load(path, map_location="cpu", weights_only=False)
        del saved["value_bins"]                          # round-6 之前的检查点没有这个键
        torch.save(saved, path)
        return model, path

    def test_the_cross_entropy_pulls_the_expectation_toward_the_outcome(self):
        """loss_mode 开着时 forward 多回 value_logits（已有的输出一个数字不动）；two-hot 标签的 CE 把期望朝真值拉。"""
        target = B._two_hot(torch.tensor([0.0, 0.5, 1.0]), 17)
        self.assertEqual(target.argmax(1).tolist(), [0, 8, 16])
        self.assertEqual(target[1].tolist(), [0.0] * 8 + [1.0] + [0.0] * 8)     # 0.5 恰在中间整格、单格
        self.assertTrue(torch.allclose(target.sum(1), torch.ones(3)))
        even = B._two_hot(torch.tensor([0.5]), 16)
        self.assertEqual((even[0, 7].item(), even[0, 8].item()), (0.5, 0.5))    # B 是偶数：相邻两格对半分
        torch.manual_seed(1)
        model = small_model()
        self.assertEqual((model.value_bins, model.loss_mode), (M.VALUE_BINS, False))   # 缺省：17 格、旗标关
        s = synthetic(16, games=4)
        kinds, t = s.row_kinds(), T.targets(s)
        with small_rows():
            batch = T.Batch(s, kinds, np.arange(16), CPU, t)
            off = model(**batch.tensors)
            self.assertEqual(len(off), len(model.output_names))                  # 旗标关着：元组和过去一样长
            model.loss_mode = True
            on = model(**batch.tensors)
            self.assertEqual(len(on), len(model.output_names) + 1)               # 末尾多回一个 value_logits
            self.assertEqual(tuple(on[-1].shape), (16, M.VALUE_BINS))
            for i, name in enumerate(model.output_names):
                self.assertTrue(torch.equal(on[i], off[i]), name)                # 旗标只添 logits，不动已有的输出
            batch.outcome = torch.ones_like(batch.outcome)                       # 标签全改成一格的赢
            batch.has_outcome = torch.ones_like(batch.has_outcome)
            before = on[model.output_names.index("value")].detach().clone()
            optimiser = torch.optim.AdamW(model.parameters(), lr=0.05)
            for _ in range(30):
                loss, _ = T.loss_of(model, batch, {"value": 1.0})
                optimiser.zero_grad()
                loss.backward()
                optimiser.step()
            after = dict(zip(model.output_names, model(**batch.tensors)))["value"].detach()
        self.assertIsNotNone(model.value[-1].weight.grad)                        # CE 的梯度流到分布头
        self.assertGreater(float(after.mean()), float(before.mean()) + 0.05)     # 期望朝真值动了

    def test_a_scalar_checkpoint_migrates_and_the_probe_accepts_it(self):
        """旧检查点装进分布头走「迁移」路：尾层改形状、γ 记进加载信息，探针的平均 |Δ| 过线（VALUE_PROBE_TOL）才收。
        z=0.05 时旧 value = σ(0.05) = 0.5125，迁移后的期望 ≈ 0.5134——|Δ| ≈ 0.001。"""
        old, path = self.legacy_checkpoint("scalar-ok.pt", bias=0.05)
        feeds = Checkpoints.feeds(0)
        loaded = T.load_model(path, CPU, card_ids=VOCAB[:8], arch_names=ARCH["names"], probe=feeds,
                              value_bins=M.VALUE_BINS)                       # fit 的写法：显式升到现在的格数，触发迁移
        info = loaded.value_init
        self.assertEqual((info["path"], info["gamma"], info["bins"]), ("migrated", M.VALUE_GAMMA, [1, M.VALUE_BINS]))
        self.assertLess(info["mean_abs_delta"], M.VALUE_PROBE_TOL)
        self.assertEqual(tuple(loaded.value[-1].weight.shape), (M.VALUE_BINS, 8))
        with torch.no_grad():
            reference = dict(zip(old.output_names, old(**feeds)))["value"]
            value = dict(zip(loaded.output_names, loaded(**feeds)))["value"]
        self.assertTrue(torch.allclose(value, reference, atol=0.02))             # 探针就是这一条：新旧 value 在闸线内
        # 同一份检查点不给 value_bins（evaluate / parity / export 的缺省路）按存盘形状原样读，一位不差。
        plain = T.load_model(path, CPU)
        self.assertEqual(plain.value_bins, 1)
        with torch.no_grad():
            as_saved = dict(zip(plain.output_names, plain(**feeds)))["value"]
        self.assertTrue(torch.equal(as_saved, reference))

    def test_calibration_pulls_a_failed_migration_back_inside_the_gate(self):
        """γ 缩放映射够不到收留线的检查点（z=1.2 的旧头，迁移探针 0.059 超线）：不带校准批走降级；带校准批时尾层以旧头输出为
        目标解一遍（f 特征预计算、只动尾层），探针复核过线、路径记 calibrated、新旧 value 对上。"""
        old, path = self.legacy_checkpoint("scalar-hot.pt", bias=1.2)
        feeds = Checkpoints.feeds(0)
        plain = T.load_model(path, CPU, card_ids=VOCAB[:8], arch_names=ARCH["names"], probe=feeds,
                             value_bins=M.VALUE_BINS)
        self.assertEqual(plain.value_init["path"], "downgraded")       # 无校准批：超线即降级（原行为不变）
        loaded = T.load_model(path, CPU, card_ids=VOCAB[:8], arch_names=ARCH["names"], probe=feeds,
                              value_bins=M.VALUE_BINS, calibrate=feeds)
        info = loaded.value_init
        self.assertEqual(info["path"], "calibrated")
        self.assertLess(info["mean_abs_delta"], M.VALUE_PROBE_TOL)
        with torch.no_grad():
            reference = dict(zip(old.output_names, old(**feeds)))["value"]
            value = dict(zip(loaded.output_names, loaded(**feeds)))["value"]
        self.assertTrue(torch.allclose(value, reference, atol=0.02))
        # 新形状的检查点对齐装载走「原生」路：没有迁移、没有 γ。
        torch.manual_seed(6)
        fresh_path = self.tmp_path / "fresh.pt"
        T.save_model(Net(len(VOCAB[:8]), dim=8, heads=2, layers=1, decks=len(ARCH["names"])), fresh_path, VOCAB[:8], ARCH["names"])
        native = T.load_model(fresh_path, CPU, card_ids=VOCAB[:8], arch_names=ARCH["names"], probe=feeds)
        self.assertEqual(native.value_init, {"path": "native", "bins": [M.VALUE_BINS, M.VALUE_BINS], "gamma": None})

    def test_a_failed_probe_downgrades_to_backbone_only(self):
        """z=0.8：旧 value = σ(0.8) = 0.690，γ=4 的迁移期望 ≈ 0.754——平均 |Δ| ≈ 0.064 超线，走降级路：
        主干照带、value 尾层零初始化，初始期望 E ≡ 0.5。"""
        _, path = self.legacy_checkpoint("scalar-skew.pt", bias=0.8)
        loaded = T.load_model(path, CPU, card_ids=VOCAB[:8], arch_names=ARCH["names"], probe=Checkpoints.feeds(0),
                              value_bins=M.VALUE_BINS)
        info = loaded.value_init
        self.assertEqual(info["path"], "downgraded")
        self.assertGreaterEqual(info["mean_abs_delta"], 0.02)
        feeds = Checkpoints.feeds(0)
        with torch.no_grad():
            value = dict(zip(loaded.output_names, loaded(**feeds)))["value"]
        self.assertTrue(torch.allclose(value, torch.full_like(value, 0.5), atol=1e-6))

    def test_a_grown_vocabulary_probe_maps_back_into_the_old_space(self):
        """词表扩张后的迁移探针：probe 在新词表空间（带新卡行、新原型行），喂旧模型前映射回旧空间——
        不映射是索引越界（新卡序号撞进旧嵌入表的哨兵行之外）或读错行（平移的序号），闸就失效。
        断言 mean_abs_delta 等于手算的「old 在映射后输入上」与「new 在原 probe 上」的差，映射读错行就露馅。"""
        old, path = self.legacy_checkpoint("scalar-grow.pt", bias=0.05)
        new_vocab = VOCAB[:8] + ["NEW_A", "NEW_B"]
        new_arch = ["Arch B", "Arch A", "NEW_ARCH"]
        feeds = Checkpoints.feeds(0)                          # 新空间：座 0 = "Arch B"，座 2 = 新原型
        feeds["deck"] = torch.full_like(feeds["deck"], 2)     # 整批都坐在旧表没有的座上
        feeds["card"][:, 1] = len(VOCAB[:8]) + 1              # 一行新卡（旧嵌入表越界的序号）
        feeds["card2"][:, 2] = -1                             # 一行 -1 哨兵，映射后仍是 -1
        loaded = T.load_model(path, CPU, card_ids=new_vocab, arch_names=new_arch, probe=feeds,
                              value_bins=M.VALUE_BINS)
        info = loaded.value_init
        self.assertEqual(info["path"], "migrated")
        old_space = dict(feeds)
        old_space["deck"] = torch.full_like(feeds["deck"], 1)         # "Arch B" 在旧表的座
        old_space["card"][:, 1] = -1                                  # 新卡进旧空间是「无」
        old_space["card2"][:, 2] = -1
        with torch.no_grad():
            reference = dict(zip(old.output_names, old(**old_space)))["value"]
            value = dict(zip(loaded.output_names, loaded(**feeds)))["value"]
        self.assertAlmostEqual(info["mean_abs_delta"], float((value - reference).abs().mean()), places=6)
        self.assertLess(info["mean_abs_delta"], M.VALUE_PROBE_TOL)

    @unittest.skipIf(onnx is None or onnxruntime is None, NO_RUNTIME)
    def test_default_flags_keep_the_export_and_the_outputs_exactly_as_before(self):
        """导出、predict/score 走缺省旗标：ONNX 的输出表照旧（没有 value_logits 这个输出）、torch 对 onnx 逐位可比，
        期望落在 0..1；旗标开关不改变 value 本身。"""
        torch.manual_seed(4)
        model = Net(len(VOCAB), dim=16, heads=2, layers=2, decks=len(ARCH["names"])).eval()
        path = self.tmp_path / "twohot.onnx"
        export(model, path, card_vocab=VOCAB, arch_vocab=ARCH["names"])
        session = onnxruntime.InferenceSession(str(path), providers=["CPUExecutionProvider"])
        names = [o.name for o in session.get_outputs()]
        self.assertEqual(names, list(OUTPUTS))                                   # 输出表照旧，没有 logits 的尾巴
        feeds = Checkpoints.feeds(0)
        # feeds 是 torch 张量；ORT 只认 numpy（torch 2.2 的旧链能隐转、新链不收）。
        got = dict(zip(names, session.run(None, {k: v.numpy() if isinstance(v, torch.Tensor) else v for k, v in feeds.items()})))
        with torch.no_grad():
            mine = dict(zip(model.output_names, model(**feeds)))
        np.testing.assert_allclose(got["value"], mine["value"].numpy(), atol=1e-5)
        self.assertTrue(((got["value"] > 0.0) & (got["value"] < 1.0)).all())     # 期望是 0..1 的胜率（支持点端点取不到）
        model.loss_mode = True
        with torch.no_grad():
            with_logits = dict(zip(model.output_names, model(**feeds)))
        self.assertTrue(torch.equal(with_logits["value"], mine["value"]))        # 旗标添的是 logits，value 不动


@unittest.skipIf(torch is None, MISSING)
class SampleCache(LeagueCase):
    """磁盘缓存：流式地建、内存映射读；和直接解码逐列相等；换了内容就原地重建、删旧的；别的目录是别的缓存。"""

    def setUp(self):
        super().setUp()
        self.saved_home = os.environ.get("SOLOSTONE_SAMPLE_CACHE")
        os.environ["SOLOSTONE_SAMPLE_CACHE"] = str(self.tmp_path / "cache")     # 这组测试数缓存目录，别的测试类建的不能算进来

    def tearDown(self):
        os.environ["SOLOSTONE_SAMPLE_CACHE"] = self.saved_home                 # None：去掉
        super().tearDown()

    def write(self, name="shard0", games=None):
        """两份文件写进 tmp_path/name，回文件清单。"""
        games = cache_games() if games is None else games
        directory = self.tmp_path / name
        directory.mkdir()
        write_samples(directory / "a.ls5", VOCAB, name, games[0::2], ARCH)
        write_samples(directory / "b.ls5", VOCAB, name, games[1::2], ARCH)
        return S.files_in(directory)

    def home(self):
        return Path(os.environ["SOLOSTONE_SAMPLE_CACHE"])

    def test_a_cached_load_equals_a_direct_decode_on_every_column(self):
        files = self.write()
        for seats in (None, [1], [1, 2]):
            direct, cached = S.load(files, seats=seats, cache=False), S.load(files, seats=seats)
            same_samples(direct, cached, str(seats))
            self.assertIsNotNone(cached.cache)
        self.assertEqual(len(list(self.home().glob("*/*/"))), 3)           # 座位筛选不同：三份缓存
        manifest = json.loads((Path(cached.cache) / "manifest.json").read_text(encoding="utf-8"))
        self.assertEqual((manifest["plan"]["decisions"], manifest["version"], len(manifest["files"])), (cached.decisions, S.CACHE_VERSION, 2))
        self.assertEqual(Path(cached.cache).name[-16:], manifest["digest"][:16])    # 目录名带着内容的摘要

    def test_the_row_columns_are_views_of_two_memory_mapped_tables_and_the_rest_is_in_memory(self):
        files = self.write()
        s = S.load(files)
        self.assertIsInstance(s.state_table, np.memmap)
        self.assertIsInstance(s.action_table, np.memmap)
        self.assertEqual((s.state_table.dtype, s.state_table.shape[1], s.action_table.shape[1]),
                         (np.int16, S.STATE_WIDTH, S.ACTION_WIDTH))
        self.assertTrue(np.shares_memory(s.card, s.state_table) and np.shares_memory(s.num, s.state_table))
        self.assertTrue(np.shares_memory(s.acard2, s.action_table) and np.shares_memory(s.anum, s.action_table))
        self.assertFalse(s.card.flags["C_CONTIGUOUS"])                    # 列视图：一个决定的状态行在表里是连着的一块
        at, size = int(s.start[2]), int(s.lengths()[2])
        self.assertTrue((s.state_table[at:at + size, 0] == s.card[at:at + size]).all())
        self.assertTrue((s.state_table[at:at + size, 3:] == s.num[at:at + size]).all())
        for name in ("start", "label", "value", "winner", "seed", "mine_profile", "my_deck"):
            self.assertNotIsInstance(getattr(s, name), np.memmap, name)   # 小数组读进内存
        s.release()                                                        # 把页放出去以后数据还在
        same_samples(S.load(files, cache=False), s, "after release")
        s.value[0] = 0.5                                                   # 小数组在内存里，改得动；行表是只读的映射
        with self.assertRaises(ValueError):
            s.card[0] = 5                                                  # 缓存不会被改掉
        self.assertEqual(s.value[0], 0.5)
        self.assertTrue(math.isnan(S.load(files).value[0]) and math.isnan(S.load(files, cache=False).value[0]))   # 没标过的还是没标过

    def test_a_changed_file_gets_a_new_cache_and_the_stale_one_is_dropped(self):
        files = self.write()
        first = S.load(files)
        old = Path(first.cache)
        self.assertEqual([path.name for path in self.home().glob("*/*")], [old.name])
        os.utime(files[0], (0, 0))                                         # 只改修改时间也算换了
        second = S.load(files)
        self.assertNotEqual(Path(second.cache), old)                       # 换了内容是另一个目录：旧的还有 first 映射着，删不掉
        same_samples(second, S.load(files, cache=False), "touched")
        write_samples(files[0], VOCAB, "shard0", cache_games()[0::2][::-1])   # 内容变了：局序倒过来，字节数不变
        stamp = os.stat(files[0])
        os.utime(files[0], (stamp.st_atime + 10, stamp.st_mtime + 10))      # 修改时间不一定马上走：明给它换一个
        third = S.load(files)
        self.assertEqual(len({Path(x.cache) for x in (first, second, third)}), 3)
        self.assertFalse(same_column(first.seed, third.seed))             # 局的次序倒了（赢家正好对称，比不了）
        same_samples(third, S.load(files, cache=False), "rewritten")
        self.assertTrue(all(path.is_dir() for path in self.home().glob("*/*")))   # 旧的两份还开着：都还在，没被删掉一半
        del first, second                                                  # 没人映射了：下一次加载把旧的扫掉
        gc.collect()
        fourth = S.load(files)
        self.assertEqual(Path(fourth.cache), Path(third.cache))
        self.assertEqual([path.name for path in self.home().glob("*/*")], [Path(third.cache).name])
        self.assertEqual(list(self.home().glob("*/*.building-*")), [])
        current = Path(third.cache)
        del third, fourth                                                  # 行表还被映射着：Windows 上删不了它
        gc.collect()
        (current / "state.npy").unlink()                                   # 缺了一个数组文件：当作坏的，重建
        same_samples(S.load(files), S.load(files, cache=False), "rebuilt")
        self.assertEqual([path.name for path in self.home().glob("*/*")], [current.name])

    def test_the_same_files_under_another_name_get_their_own_cache(self):
        files = self.write()
        first = S.load(files)
        other = self.tmp_path / "hardlinks"
        other.mkdir()
        for path in files:
            try:
                os.link(path, other / path.name)                          # 硬链接：大小、修改时间都一样，只是路径不同
            except OSError:
                shutil.copy2(path, other / path.name)
        second = S.load(S.files_in(other))
        self.assertNotEqual(first.cache, second.cache)
        self.assertNotEqual(Path(first.cache).name.split("-")[0], Path(second.cache).name.split("-")[0])   # 身份就不同
        self.assertEqual(len(list(self.home().glob("*/*"))), 2)
        same_samples(first, second, "hardlinked")

    def test_a_failed_build_leaves_no_half_cache(self):
        files = self.write()
        files[1].write_bytes(files[1].read_bytes()[:-4])                   # 截在文件尾里
        with self.assertRaisesRegex(ValueError, "trailer"):
            S.load(files)
        self.assertEqual(list(self.home().glob("*")), [])                     # 量尺寸就报了错：连版本的目录都没建
        version = self.home() / f"samples-5-v{S.CACHE_VERSION}"
        stale, fresh, mine = (version / name for name in ("other.1234.building-999", "other.1234.building-998", "abcd.5678.building-997"))
        for path in (stale, fresh, mine):
            path.mkdir(parents=True)
            (path / "state.npy").write_bytes(b"x")
        os.utime(stale / "state.npy", (0, 0))                                   # 崩了留下的：一个钟头没动过
        (mine / "state.npy").unlink()                                           # 刚建出来还是空的
        write_samples(files[1], VOCAB, "shard0", cache_games()[1::2])
        same_samples(S.load(files), S.load(files, cache=False), "after the failure")
        self.assertEqual(sorted(path.name for path in version.glob("*.building-*")), sorted([fresh.name, mine.name]))   # 旧的扫掉了，刚动过的和空的没动

    def test_labels_and_seen_cards_read_the_table_in_pieces_and_get_the_same_answer(self):
        s = S.load(self.write("pieces"))
        idx = np.array([0, 1, 2, 5, 9])
        chosen = np.zeros(s.decisions, dtype=bool)
        chosen[idx] = True
        rows, arows = np.repeat(chosen, s.lengths()), np.repeat(chosen, s.action_lengths())
        whole = np.unique(np.concatenate([s.card[rows], s.card2[rows], s.acard[arows], s.acard2[arows]]).astype(np.int64))   # 一次全取的写法
        row = s.start[:-1, None] + S.CANDIDATE_START + np.arange(8)[None, :]
        candidate = s.deck[np.minimum(row, s.rows - 1)].astype(np.int64)
        candidate[np.arange(S.CANDIDATE_START, S.CANDIDATE_START + 8)[None, :] >= s.lengths()[:, None]] = -1
        self.assertGreaterEqual(len(whole), 4)                                  # 不是空话：有卡、有候选行
        self.assertTrue((candidate >= 0).any())
        saved = B.LABEL_CHUNK
        for chunk in (1, 3, 10 ** 6):                                          # 一段一个决定、一段三个、一段全装下
            B.LABEL_CHUNK = chunk
            try:
                self.assertTrue(np.array_equal(T.targets(s).candidate, candidate), chunk)
                self.assertTrue(torch.equal(T.training_cards(s, idx), torch.from_numpy(whole)), chunk)
                self.assertEqual(T.training_cards(s, np.array([], dtype=np.int64)).tolist(), [], chunk)
            finally:
                B.LABEL_CHUNK = saved
        plain = S.load(S.files_in(self.tmp_path / "pieces"), cache=False)
        self.assertTrue(torch.equal(T.training_cards(plain, idx), torch.from_numpy(whole)))   # 解码进内存的那份也一样

    def test_visits_are_stored_as_one_ragged_array_and_read_on_demand(self):
        s = S.load(self.write())
        self.assertIsInstance(s.visits, S.Ragged)
        where = int(np.nonzero(s.label == -2)[0][0])
        self.assertEqual(s.visits[where].tolist(), [3, 9, 4])
        self.assertEqual(s.visits[where].dtype, np.int32)
        self.assertIsNone(s.visits[where - 1])
        picked = s.visits[np.array([where, 0])]
        self.assertEqual((picked.dtype, picked.shape), (object, (2,)))
        self.assertEqual(picked[0].tolist(), [3, 9, 4])
        self.assertIsNone(picked[1])
        self.assertEqual([x for x in s.visits[np.nonzero(s.label == -2)[0]]][0].tolist(), [3, 9, 4])
        with self.assertRaises(TypeError):
            s.visits[where] = [1, 2]
        with self.assertRaises(IndexError):
            s.visits[len(s.visits)]
        self.assertIsNone(S.load(self.write("seat1"), seats=[1]).visits[0])
        self.assertEqual(int((S.load(self.write("seat1b"), seats=[1]).visits.has).sum()), 0)
        # 批次里的访问次数答案：缓存来的和解码来的一样进策略的目标分布。
        torch.manual_seed(15)
        kinds, t = s.row_kinds(), T.targets(s)
        model = Net(len(VOCAB), dim=8, heads=2, layers=1, decks=3, head_set="v1")
        with small_rows():
            cached = T.Batch(s, kinds, np.array([where]), CPU, t)
            plain = T.Batch(S.load(S.files_in(self.tmp_path / "shard0"), cache=False), kinds, np.array([where]), CPU, t)
            a = T.loss_of(model, cached, {"policy": 1.0})[1]["policy"]
            b = T.loss_of(model, plain, {"policy": 1.0})[1]["policy"]
        self.assertTrue(torch.equal(cached.visit_target, plain.visit_target))
        self.assertEqual((float(a), cached.visit_target.tolist()), (float(b), [[0.1875, 0.5625, 0.25]]))

    def test_the_extra_directory_joins_one_cache_and_the_environment_moves_the_cache(self):
        files, more = self.write(), self.write("extra", cache_games()[:1])
        both = S.load(files + more)
        same_samples(both, S.load(files + more, cache=False), "extra")
        self.assertEqual((both.games, len(both.run)), (8, len(files + more)))
        self.assertEqual(len(files + more), 4)
        self.assertEqual(len(list(self.home().glob("*/*/"))), 1)           # --extra 的整份清单是一份缓存，不是两份
        moved = self.tmp_path / "elsewhere"
        home = self.home()
        try:
            os.environ["SOLOSTONE_SAMPLE_CACHE"] = str(moved)
            self.assertTrue(Path(S.load(files).cache).is_relative_to(moved))
            for off in ("off", "", "0"):
                os.environ["SOLOSTONE_SAMPLE_CACHE"] = off
                self.assertIsNone(S.load(files).cache)
                self.assertIsNone(S.cache_root())
        finally:
            os.environ["SOLOSTONE_SAMPLE_CACHE"] = str(home)
        self.assertEqual(S.cache_root(), home)

    def test_the_default_cache_home_is_under_private_and_a_missing_file_says_so(self):
        saved = os.environ.pop("SOLOSTONE_SAMPLE_CACHE")
        try:
            self.assertEqual(S.cache_root(), S.CACHE_HOME)
            parts = S.CACHE_HOME.resolve().parts
            self.assertEqual(parts[-3:], ("private", "train-run", "cache"))
            self.assertEqual(S.CACHE_HOME.resolve().parents[2], Path(__file__).resolve().parents[2])   # 仓库根
        finally:
            os.environ["SOLOSTONE_SAMPLE_CACHE"] = saved
        with self.assertRaisesRegex(FileNotFoundError, "no such sample file"):
            S.load([self.tmp_path / "nope.ls5"])
        self.assertEqual(list(self.home().glob("*")), [])


@unittest.skipIf(torch is None, MISSING)
class Sampling(LeagueCase):
    """按长度分桶的批次（缺省关）和后台预取：每个决定一轮恰好在一批里；分桶的批是带里随机的一份、换牌的决定每一批都有；
    关掉时和以前的取样一字不差；预取送上来的是同一批张量。"""

    def setUp(self):
        super().setUp()
        self.s = synthetic(1000)                        # 750 个普通决定（3 个动作）、250 个换牌（没有动作）；10 局
        self.kinds = self.s.row_kinds()
        self.t = T.targets(self.s)
        self.order = np.random.default_rng(5).permutation(self.s.decisions)
        self.lengths, self.action_lengths = self.s.lengths(), self.s.action_lengths()

    def cut(self, size, **flags):
        return list(T.batch_indices(self.order, self.lengths, self.action_lengths, size, **flags))

    def test_every_decision_is_in_exactly_one_batch_of_the_right_sizes(self):
        for size, chunk in ((64, 64), (7, 1), (48, 2), (333, 64)):          # 段的大小从 7 个决定到 64 批都试
            saved = B.BUCKET_BATCHES
            B.BUCKET_BATCHES = chunk
            try:
                parts = self.cut(size, bucket=True, seed=[1, 2])
            finally:
                B.BUCKET_BATCHES = saved
            joined = np.concatenate(parts)
            self.assertEqual(sorted(joined.tolist()), list(range(1000)), size)
            self.assertEqual(len(parts), math.ceil(1000 / size))
            self.assertEqual(sorted(map(len, parts))[0], 1000 % size)       # 只有最后切出来的那一批可能不满
            self.assertEqual([len(part) for part in parts if len(part) != size].count(1000 % size), 1)
            self.assertTrue(all(len(part) in (size, 1000 % size) for part in parts))

    def test_buckets_are_bands_of_random_decisions_and_the_mulligan_ones_are_in_every_batch(self):
        rng = np.random.default_rng(9)
        lengths, actions = rng.integers(37, 124, 4000), np.where(rng.random(4000) < 0.04, 0, rng.integers(1, 12, 4000))   # 37 到 123：11 条整带
        order = rng.permutation(4000)                                        # 4000 个：一段（64 批）装得下，一条带里的格子比一批大
        position = np.empty(4000, dtype=np.int64)
        position[order] = np.arange(4000)

        def band(picked):
            return ((np.maximum(lengths[picked], 28) - 28) // T.BUCKET_ROWS * 64
                    + np.floor(np.log2(np.maximum(actions[picked], 1))).astype(np.int64))

        parts = T.bucketed(order, lengths, actions, 64)
        self.assertEqual(sorted(np.concatenate(parts).tolist()), list(range(4000)))
        self.assertEqual([len(part) for part in parts], [64] * (4000 // 64) + [4000 % 64])
        spread = [int((actions[part] == 0).sum()) for part in parts[:-1]]
        self.assertEqual((min(spread), max(spread)), (2, 3))                # 每一批都有两三个换牌的决定：4% 撒得很匀
        for at, part in enumerate(parts):
            counted = actions[part] > 0
            self.assertTrue(counted.any(), at)                              # 每一批都有不是换牌的决定
            self.assertTrue((np.diff(band(part[counted])) >= 0).all(), at)   # 按带排，换牌的撒在每批的后头
            self.assertLessEqual(int(lengths[part[counted]].max() - lengths[part[counted]].min()), 2 * T.BUCKET_ROWS - 1, at)   # 至多跨相邻的两条带
            rows = (np.maximum(lengths[part[counted]], 28) - 28) // T.BUCKET_ROWS
            for one in np.unique(rows):                                       # 同一条状态行带里，动作行至多跨相邻的三条带（格子不一定比一批大）
                inside = part[counted][rows == one]
                self.assertLessEqual(int(actions[inside].max()), 8 * max(1, int(actions[inside].min())), (at, one))
            for one in np.unique(band(part[counted])):
                self.assertTrue((np.diff(position[part[counted][band(part[counted]) == one]]) > 0).all(), (at, one))   # 带里是进来的随机次序

        parts = self.cut(64, bucket=True, seed=[1, 2])                      # 这组的 1000 个决定是一段：250 个换牌撒进 15 整批
        self.assertEqual(len(parts), 16)
        self.assertEqual(sorted(int((self.action_lengths[part] == 0).sum()) for part in parts), [0] + [16] * 5 + [17] * 10)
        self.assertEqual([p.tolist() for p in self.cut(64, bucket=True, seed=[1, 2])], [p.tolist() for p in parts])   # 种子定了次序就定了
        self.assertNotEqual([p.tolist() for p in parts], [p.tolist() for p in T.bucketed(self.order, self.lengths, self.action_lengths, 64)])
        with small_rows(40, 8):
            widths = [b.tensors["a_card"].shape[1] for b in T.iterate(self.s, self.kinds, self.order, 64, CPU, self.t, bucket=True, seed=3)]
        self.assertEqual(widths, [3] * 16)                                  # 每一批都带着普通决定：动作列补到 3，没有纯换牌的一批

    def test_switched_off_the_sampler_is_byte_identical_to_the_old_one(self):
        with small_rows(40, 8):
            new = list(T.iterate(self.s, self.kinds, self.order, 64, CPU, self.t))
            old = [T.Batch(self.s, self.kinds, self.order[at:at + 64], CPU, self.t) for at in range(0, 1000, 64)]
        self.assertEqual([b.idx.tolist() for b in new], [b.idx.tolist() for b in old])
        for a, b in zip(old, new):
            for key in a.tensors:
                self.assertTrue(torch.equal(a.tensors[key], b.tensors[key]), key)
            self.assertTrue(torch.equal(a.label, b.label) and torch.equal(a.belief, b.belief) and torch.equal(a.hand, b.hand))

    def test_prefetch_yields_the_same_batches_and_passes_errors_through(self):
        with small_rows(40, 8):
            inline = list(T.iterate(self.s, self.kinds, self.order[:300], 64, CPU, self.t))
            ahead = list(T.prefetch(T.iterate(self.s, self.kinds, self.order[:300], 64, CPU, self.t), CPU, 2))
            same = list(T.prefetch(iter(inline), CPU, 0))
        self.assertEqual(len(ahead), 5)
        for a, b in zip(inline, ahead):
            for key in a.tensors:
                self.assertTrue(torch.equal(a.tensors[key], b.tensors[key]), key)
        self.assertTrue(all(a is b for a, b in zip(inline, same)))

        def broken():
            yield inline[0]
            raise ValueError("a broken file")

        with self.assertRaisesRegex(ValueError, "broken file"):
            list(T.prefetch(broken(), CPU, 2))
        first = next(T.prefetch(T.iterate(self.s, self.kinds, self.order, 64, CPU, self.t), CPU, 2))   # 只拿一批就扔掉：线程自己收场
        self.assertEqual(len(first.idx), 64)
        torch.manual_seed(16)
        model = small_model()
        with small_rows():
            batch = T.Batch(self.s, self.kinds, np.arange(64), CPU, self.t)
            total, numbers = T.loss_of(model, batch, T.DEFAULT_WEIGHTS)
            later_total, later = T.loss_of(model, batch, T.DEFAULT_WEIGHTS, numbers=False)
        self.assertTrue(torch.equal(total, later_total))
        for key, value in numbers.items():
            self.assertIsInstance(later[key], torch.Tensor)
            self.assertEqual(value, float(later[key]))
        self.assertTrue(all(not value.requires_grad for value in later.values()))


@unittest.skipIf(torch is None, MISSING)
class Routes(LeagueCase):
    """路线标签：赢了的训练局按终局痕迹和回合数聚类；类按平均回合数从短到长编号；存盘按卡牌 ID。"""

    def records(self, directory, holdout=True):
        """写到 directory/a.ls5：12 局 deck-A，偶数局赢；赢局里局号 % 4 == 0 的痕迹是卡 3 一张、% 4 == 2 的是卡 5 两张，
        回合数 10 + 局号（两类平均 14 和 16 回合）。holdout 给了再加一局留出的 deck-A（种子 20：卡 9 九张、40 回合）；
        最后是 deck-B 一局赢了、deck-C 两局都输。"""
        records = [traced(1 if g % 2 == 0 else 2, 10 + g, [(3, 1)] if g % 4 == 0 else [(5, 2)], seed=g + 1) for g in range(12)]
        if holdout:
            records.append(traced(1, 40, [(9, 9)], seed=20))
        records += [traced(1, 30, [(9, 1)], deck="deck-B", seed=13),
                    traced(2, 20, [(3, 1)], deck="deck-C", seed=14), traced(2, 21, [(5, 1)], deck="deck-C", seed=15)]
        (self.tmp_path / directory).mkdir()
        write_samples(self.tmp_path / directory / "a.ls5", VOCAB, "shard0", records, ARCH)
        return S.load([self.tmp_path / directory / "a.ls5"])

    def test_routes_are_fitted_on_won_training_records_only_and_numbered_by_length(self):
        with_extra, without = self.records("with"), self.records("without", holdout=False)
        won = np.nonzero(with_extra.won())[0]
        self.assertEqual(won.tolist(), [0, 2, 4, 6, 8, 10, 12, 13])            # 12 号是留出的那局，13 号是 deck-B 的
        hold = T.holdout_mask(with_extra.seed, 10, 1)
        self.assertEqual(np.nonzero(hold)[0].tolist(), [9, 12])                 # 种子个位是 0 的留出
        routes = S.Routes.fit(with_extra, won[~hold[won]], classes=2, min_games=2)
        self.assertEqual(routes.keys, ["deck-A"])
        label = routes.label(with_extra)
        self.assertEqual(label[[0, 2, 4, 6, 8, 10]].tolist(), [0, 1, 0, 1, 0, 1])   # 卡 3 的局平均 14 回合是 0 类，卡 5 的 16 回合是 1 类
        self.assertEqual(label[12], 1)                                           # 留出的那局：读的时候归最近的类（40 回合最长：1 类）
        self.assertEqual((label[13], label[14], label[15]), (-1, -1, -1))       # 赢局太少的牌表、没有赢局的牌表：不聚
        deck = routes.decks["deck-A"]
        self.assertEqual((deck["cards"], deck["games"], deck["sizes"]), ([3, 5], 6, [3, 3]))
        self.assertEqual((len(deck["spread"]), deck["spread"][0]), (S.ROUTE_SPREAD_UP_TO, 1.0))
        self.assertLess(deck["spread"][1], 1.0)
        # 只用训练一边：留出的那局在不在文件里，中心都一样；它要是混进训练一边，中心就偏了。
        plain = S.Routes.fit(without, np.nonzero(without.won())[0], classes=2, min_games=2)
        self.assertEqual(plain.decks["deck-A"], deck)
        leaked = S.Routes.fit(with_extra, won, classes=2, min_games=2).decks["deck-A"]
        self.assertEqual(leaked["games"], 7)
        self.assertNotEqual(leaked["mean"], deck["mean"])

    def test_representatives_name_the_cards_a_class_plays_more(self):
        s = self.records("with")
        won = np.nonzero(s.won() & ~T.holdout_mask(s.seed, 10, 1))[0]
        rep = S.Routes.fit(s, won, classes=2, min_games=2).representatives(s.vocab)["deck-A"]
        self.assertEqual([c["cards"] for c in rep], [[(VOCAB[3], 0.5)], [(VOCAB[5], 1.0)]])   # 卡 3 的局比平均多打 0.5 张，卡 5 的多 2 张
        self.assertEqual([c["turns"] for c in rep], [14.0, 16.0])

    def test_a_deck_with_too_few_won_games_is_not_clustered(self):
        s = self.records("without", holdout=False)
        routes = S.Routes.fit(s, np.nonzero(s.won())[0], classes=2, min_games=7)     # 门槛高过 deck-A 的 6 局
        self.assertEqual(routes.keys, [])
        self.assertEqual(set(routes.label(s).tolist()), {-1})
        self.assertEqual(T.targets(s, routes).has_route.tolist(), [False] * s.games)

    def test_extending_keeps_the_centres_of_decks_it_already_has(self):
        s = self.records("with")
        train_won = np.nonzero(s.won() & ~T.holdout_mask(s.seed, 10, 1))[0]
        routes = S.Routes.fit(s, train_won, classes=2, min_games=2)
        self.assertEqual(routes.extended(s, train_won).decks, routes.decks)          # 没有新的牌表够格：原样
        more = self.tmp_path / "more.ls5"
        write_samples(more, VOCAB, "shard1", [traced(1, 31, [(9, 2)], deck="deck-B", seed=16),
                                              traced(1, 33, [(8, 1)], deck="deck-B", seed=17)], ARCH)
        both = S.load([self.tmp_path / "with" / "a.ls5", more])
        won_both = np.nonzero(both.won() & ~T.holdout_mask(both.seed, 10, 1))[0]
        after = routes.extended(both, won_both)
        self.assertEqual(after.keys, ["deck-A", "deck-B"])
        self.assertEqual(after.decks["deck-A"], routes.decks["deck-A"])              # 已有的牌表中心不变（类号的含义不变）
        self.assertEqual((after.classes, after.min_games, after.decks["deck-B"]["games"]), (2, 2, 3))
        self.assertEqual(set(after.label(both)[won_both].tolist()), {0, 1})

    def test_routes_round_trip_through_json_by_card_id(self):
        s = synthetic(20)
        won = np.nonzero(s.won())[0]
        routes = routes_for(s)
        data = json.loads(json.dumps(routes.to_json(s.vocab)))                      # 存得进 JSON
        self.assertEqual((data["classes"], data["min_games"]), (2, 2))
        self.assertEqual(data["decks"]["deck-A"]["cards"], [SVOCAB[3], SVOCAB[5]])   # 特征卡是卡牌 ID，不是序号
        flipped = list(reversed(SVOCAB))                                            # 换一份倒着排的词表
        other = copy.copy(s)
        other.vocab = flipped
        other.trace = np.array([[(len(SVOCAB) - 1 - card, copies) for card, copies in trace] for trace in s.trace], dtype=object)
        back = S.Routes.from_json(data, flipped)
        self.assertEqual(back.decks["deck-A"]["cards"], [len(SVOCAB) - 1 - 3, len(SVOCAB) - 1 - 5])
        self.assertTrue((back.label(other) == routes.label(s)).all())
        self.assertTrue(np.allclose(back.standard(other, won, "deck-A"), routes.standard(s, won, "deck-A")))
        fewer = S.Routes.from_json(data, [card for card in SVOCAB if card != SVOCAB[5]])   # 新词表里没有卡 5：那一列的特征恒是 0
        self.assertEqual(fewer.decks["deck-A"]["cards"], [3, -1])
        self.assertTrue((fewer.features(s, won, "deck-A")[:, 1] == 0).all())
        self.assertTrue(np.allclose(fewer.standard(s, won, "deck-A")[:, 0], routes.standard(s, won, "deck-A")[:, 0]))

    def test_the_knee_of_the_measured_spread_curve_is_four_classes(self):
        curve = [1.000, 0.893, 0.858, 0.829, 0.806, 0.790, 0.776, 0.766, 0.757, 0.749, 0.741, 0.734]   # 第 0 轮 9,002 份赢局量出来的
        self.assertEqual(S.knee(curve), 4)
        self.assertEqual(M.ROUTE_CLASSES, 4)
        self.assertEqual(S.knee([1.0, 0.5, 0.5, 0.5]), 2)
        self.assertEqual(S.knee([1.0]), 1)


@unittest.skipIf(torch is None, MISSING)
class HeadSets(LeagueCase):
    """三个头集和规模表：value（V）、v1（今天的三个头）、v2（七个头）；权重是 0 的头不训；卡牌身份嵌入的初值和衰减。"""

    def test_the_three_head_sets_and_explicit_lists(self):
        self.assertEqual(HEAD_SETS["value"], ("value",))
        self.assertEqual(HEAD_SETS["v1"], ("value", "policy", "keep"))
        self.assertEqual(set(HEAD_SETS["v2"]), set(T.HEADS))
        self.assertEqual(M.head_set_arg("value+belief"), ("value", "belief"))
        self.assertEqual(T.heads_arg("v1"), HEAD_SETS["v1"])
        for bad in ("nope", ""):
            with self.assertRaises(ValueError):
                M.head_set_arg(bad)
            with self.assertRaises(argparse.ArgumentTypeError):
                T.heads_arg(bad)
        model = Net(len(SVOCAB), dim=8, heads=2, layers=1, decks=3, head_set="value")
        self.assertEqual(model.output_names, ("value", "unseen"))
        model.set_heads(HEAD_SETS["v1"])
        self.assertEqual(model.output_names, ("logits", "value", "keep", "unseen"))
        model.set_heads(M.head_set_arg("value+belief"))
        self.assertEqual(model.output_names, ("value", "belief", "unseen"))
        model.set_heads(HEAD_SETS["v2"])
        self.assertEqual(model.output_names, OUTPUTS)
        self.assertEqual(T.weights("route=0,belief=0.5"), {"route": 0.0, "belief": 0.5})
        self.assertEqual(T.weights(""), {})
        with self.assertRaises(argparse.ArgumentTypeError):
            T.weights("nope=1")
        self.assertEqual((T.sizes_arg("s,L"), T.int_list("32,64")), (["S", "L"], [32, 64]))
        with self.assertRaises(argparse.ArgumentTypeError):
            T.sizes_arg("XL")

    def test_the_three_sizes_are_s_m_l_and_m_is_about_two_and_a_half_million_parameters(self):
        self.assertEqual(SIZES, {"S": (96, 3, 4), "M": (128, 4, 4), "L": (192, 6, 8)})
        counts = {size: sum(p.numel() for p in Net(11521, dim=dim, heads=heads, layers=layers, decks=32).parameters())
                  for size, (dim, layers, heads) in SIZES.items()}
        self.assertLess(counts["S"], counts["M"])
        self.assertLess(counts["M"], counts["L"])
        self.assertTrue(1_400_000 < counts["S"] < 1_700_000, counts)
        self.assertTrue(2_200_000 < counts["M"] < 2_800_000, counts)
        self.assertTrue(4_900_000 < counts["L"] < 5_500_000, counts)

    def test_a_head_with_weight_zero_is_neither_trained_nor_exported(self):
        s = synthetic(40)
        kinds = s.row_kinds()
        t = T.targets(s, routes_for(s))
        torch.manual_seed(9)
        model = small_model()
        with small_rows():
            loss, each = T.loss_of(model, T.Batch(s, kinds, np.arange(40), CPU, t), {**T.DEFAULT_WEIGHTS, "route": 0})
            loss.backward()
        self.assertEqual(sorted(each), sorted(head for head in T.HEADS if head != "route"))
        self.assertIsNone(model.route.weight.grad)                       # 没进计算图：没有梯度
        self.assertIsNotNone(model.belief.weight.grad)
        kept = tuple(head for head in T.HEADS if head != "route")        # fit 就这么从头集里拿掉它：导出里也没有这个输出
        model.set_heads(kept)
        self.assertEqual(model.output_names, ("logits", "value", "win_now", "lose_soon", "keep", "belief", "unseen"))

    def test_an_untrained_card_embedding_barely_moves_its_row_and_counts_as_unseen(self):
        torch.manual_seed(8)
        model = small_model("value")
        self.assertLess(float(model.card.weight.detach().abs().max()), 0.1)     # N(0, 0.02²)
        self.assertLess(float(model.deck.weight[:-1].detach().abs().max()), 0.1)
        self.assertEqual(float(model.card.weight[-1].detach().abs().sum()) + float(model.deck.weight[-1].detach().abs().sum()), 0.0)   # 「没有」的那一行是 0
        decay, free = model.decay_parameters()
        self.assertEqual({id(p) for p in free}, {id(model.card.weight), id(model.deck.weight)})
        self.assertEqual(len(decay) + len(free), len(list(model.parameters())))
        s = synthetic(4)
        kinds = s.row_kinds()
        captured = []
        hook = model.blocks[0].register_forward_pre_hook(lambda module, args: captured.append(args[0].detach().clone()))
        with small_rows():
            batch = T.Batch(s, kinds, np.array([0]), CPU)
            other = dict(batch.tensors)
            other["card"] = batch.tensors["card"].clone()
            other["card"][0, 5] = -1                                    # 第 5 行：一张没训过的卡，换成「没有卡」
            with torch.no_grad():
                first = dict(zip(model.output_names, model(**batch.tensors)))
                second = dict(zip(model.output_names, model(**other)))
        hook.remove()
        self.assertLess(float((captured[0][0, 5] - captured[1][0, 5]).norm()), 0.1)
        self.assertEqual(int(first["unseen"][0]) - int(second["unseen"][0]), 1)
        rows = slice(int(s.start[0]), int(s.start[1]))
        model.mark_seen(torch.tensor([int(c) for c in np.unique(np.concatenate([s.card[rows], s.card2[rows]])) if c >= 0]))
        with small_rows(), torch.no_grad():
            after = dict(zip(model.output_names, model(**batch.tensors)))
        self.assertEqual(int(after["unseen"][0]), 0)                    # 见过以后不再数


@unittest.skipIf(torch is None, MISSING)
class Learning(LeagueCase):
    """七个头各自学得会一条编出来的规则（synthetic 的说明）：损失、掩码、梯度的路都通。"""

    def test_the_seven_heads_learn_a_made_up_rule(self):
        s = synthetic(480, games=20)
        kinds = s.row_kinds()
        routes = S.Routes.fit(s, np.nonzero(s.won())[0], classes=2, min_games=2)
        t = T.targets(s, routes)
        idx = np.arange(s.decisions)
        torch.manual_seed(11)
        model = Net(len(s.vocab), dim=16, heads=4, layers=1, decks=len(ARCH["names"]))
        model.loss_mode = True                       # fit 的真实损失形态：分布头的交叉熵（two-hot 标签），不是标量 BCE
        decay, free = model.decay_parameters()
        optimiser = torch.optim.AdamW([{"params": decay, "weight_decay": 0.01}, {"params": free, "weight_decay": 0.0}], lr=3e-3)
        with small_rows():
            for epoch in range(200):                                      # 信念头最慢（探针：100 轮 0.64，150 轮 1.0）
                model.train()
                for batch in T.iterate(s, kinds, np.random.default_rng(epoch).permutation(idx), 240, CPU, t):
                    loss, _ = T.loss_of(model, batch, T.DEFAULT_WEIGHTS)
                    optimiser.zero_grad()
                    loss.backward()
                    torch.nn.utils.clip_grad_norm_(model.parameters(), 1.0)
                    optimiser.step()
            result = T.score(model, s, kinds, idx, CPU, t=t)
            p = T.predict(model, s, kinds, idx, CPU, t=t)
        has = t.has_roll
        self.assertEqual((int(has.sum()), result["route"]["decisions"], result["belief"]["decisions"]), (72, 240, 480))
        self.assertLess(result["brier"], 0.1)                               # 价值：偶数局赢
        self.assertGreater(result["agreement"], 0.9)                        # 策略：留和手牌同卡的动作
        self.assertGreater(result["mulligan"]["exact"], 0.9)                # 换牌：偶数卡留
        self.assertGreater(T.auc(p["win_now"][has], t.win_now[has] >= 1), 0.9)     # 终结：全局行第 0 格
        self.assertGreater(T.auc(p["lose_soon"][has], t.lose_soon[has] >= 1), 0.9)  # 威胁：全局行第 1 格
        self.assertGreater(result["belief"]["top-1"], 0.9)                  # 信念：候选行第 0 格是 1 的那一行
        self.assertGreater(result["route"]["accuracy"], 0.8)                # 路线：赢局的局号 % 4


@unittest.skipIf(torch is None, MISSING)
class IdentityDropout(LeagueCase):
    """身份 dropout：摘法（和评估消融同一个函数）、按决定采样、摘了的决定不进信念的损失；forward 和检查点不变。"""

    def test_dropping_the_opponent_identity_voids_the_candidate_rows_and_dropping_the_own_one_the_deck_row(self):
        s = synthetic(8, games=4)
        batch = next(iter(T.iterate(s, s.row_kinds(), np.arange(s.decisions), 8, CPU, T.targets(s))))
        before = {key: value.clone() for key, value in batch.tensors.items()}
        no, yes = torch.zeros(8, 1, dtype=torch.bool), torch.ones(8, 1, dtype=torch.bool)
        out = M.drop_identity(batch.tensors, yes, no)
        self.assertTrue((out["deck"][:, 10:18] == -1).all() and (out["valid"][:, 10:18] == 0).all() and (out["deck_valid"][:, 1:] == 0).all())
        self.assertTrue((out["deck_valid"][:, 0] == 1).all() and torch.equal(out["deck_num"][:, 0], before["deck_num"][:, 0]))
        self.assertTrue(torch.equal(out["deck"][:, 9], before["deck"][:, 9]))            # 自己的原型没摘
        out = M.drop_identity(batch.tensors, no, yes)
        self.assertTrue((out["deck"][:, 9] == -1).all() and (out["deck_valid"][:, 0] == 0).all() and (out["deck_num"][:, 0] == 0).all())
        self.assertTrue(torch.equal(out["deck"][:, 10:18], before["deck"][:, 10:18]) and torch.equal(out["valid"][:, 10:18], before["valid"][:, 10:18]))
        half = torch.tensor([[True], [False]] * 4)
        out = M.drop_identity(batch.tensors, half, no)                                  # 逐个决定：只为真的摘
        self.assertTrue((out["deck"][0::2, 10:18] == -1).all() and torch.equal(out["deck"][1::2], before["deck"][1::2]))
        for key, value in batch.tensors.items():                                         # 原来的输入没动，没摘的张量原样共享
            self.assertTrue(torch.equal(value, before[key]))
        self.assertIs(out["card"], batch.tensors["card"])

    def test_the_switch_samples_per_decision_and_the_dropped_decisions_leave_the_belief_loss(self):
        model = small_model()
        self.assertEqual(model.identity_dropout, 0.0)                                    # 缺省关着
        none, own_none = model.identity_masks(200, CPU)
        self.assertFalse(none.any() or own_none.any())
        model.identity_dropout = 1.0
        opponent, own = model.identity_masks(16, CPU)
        self.assertEqual((tuple(opponent.shape), bool(opponent.all()), bool(own.all())), ((16, 1), True, True))
        for bad in (-0.1, 1.5):
            model.identity_dropout = bad
            with self.assertRaisesRegex(ValueError, "identity_dropout must be in"):
                model.identity_masks(4, CPU)
        s = synthetic(240, games=12)
        kinds = s.row_kinds()
        t = T.targets(s, routes_for(s))
        model.identity_dropout = 1.0
        batch = next(iter(T.iterate(s, kinds, np.arange(64), 64, CPU, t)))
        opponent, own = model.identity_masks(len(batch.idx), CPU)
        batch.tensors = M.drop_identity(batch.tensors, opponent, own)
        with torch.no_grad():
            belief = dict(zip(model.output_names, model(**batch.tensors)))["belief"]
            self.assertTrue((belief == 0).all())                                         # 候选行全作废：信念头没有输出
            unmasked = T.loss_of(model, batch, T.DEFAULT_WEIGHTS)[1]["belief"]            # 不掩的话每个决定是 -log(1e-8)
        self.assertGreater(unmasked, 10.0)
        batch.has_belief = batch.has_belief & ~opponent.squeeze(1)                        # fit 的做法：摘了的不进信念的损失
        with torch.no_grad():
            masked = T.loss_of(model, batch, T.DEFAULT_WEIGHTS)[1]
        self.assertEqual(masked["belief"], 0.0)
        self.assertTrue(all(math.isfinite(value) for value in masked.values()))
        self.assertNotIn("identity_dropout", dict(model.state_dict()))                   # 开关不进检查点


def baseline_records():
    """固定胜率基线用的记录：都是二号位记的，每局一个换牌决定、一个普通决定。训练的一边：D1 对 Arch B 我先手的 20 局
    （15 赢、4 输、1 平）、对 Arch C 我先手的 25 局（5 赢），另有一局没打完的；留出的一边 7 局。"""
    def game(deck, their, first, winner, seed, finished=1):
        return dict(winner=winner, finished=finished, turns=12, mine_arch=0, their_arch=their, stats=[0] * 8, seed=seed,
                    first=first, mine_deck=deck, trace=[(3, 1)],
                    decisions=[decision(2, 0, 0, 1, 1, seed=seed, hand=1, mine=0, theirs=0, counts=0, actions=0),
                               decision(2, 3, 1, 0, 2, seed=seed + 1, hand=1, mine=0, theirs=1, counts=1, actions=2)])
    train = [game("D1", 1, 2, 2 if i < 15 else 1 if i < 19 else 0, 100 + i) for i in range(20)]
    train += [game("D1", 2, 2, 2 if i < 5 else 1, 200 + i) for i in range(25)]
    train.append(game("D1", 1, 2, 2, 400, finished=0))
    held = [game("D1", 1, 2, 2, 301), game("D1", 1, 2, 1, 302), game("D1", 1, 1, 2, 303), game("D1", 1, 1, 2, 304),
            game("D1", 1, 1, 1, 305), game("D1", 2, 1, 2, 306), game("D9", 0, 1, 2, 307)]
    return train, held


def frozen_samples(directory):
    data = write_seeded(directory)
    lock = directory.parent / "corpus.json"
    T.main(["freeze", "--samples", str(data), "--holdout-frac", "0.5", "--out", str(lock)])
    return lock


def write_seeded(directory):
    """40 份记录分两份文件（一个种子两份：两个座位）。"""
    directory.mkdir()
    records = seeded_records(40)
    write_samples(directory / "a.ls5", VOCAB, "shard1", records[0::2], ARCH)
    write_samples(directory / "b.ls5", VOCAB, "shard2", records[1::2], ARCH)
    return directory


@unittest.skipIf(torch is None, MISSING)
class Evaluation(LeagueCase):
    """评估表的各个量：排序能力、校准、只看伤害的对照、固定胜率基线、五条验收线。"""

    def test_auc_ranks_ties_halfway_and_refuses_an_empty_side(self):
        self.assertEqual(T.auc([0.1, 0.2, 0.3, 0.4], [False, False, True, True]), 1.0)
        self.assertEqual(T.auc([0.4, 0.3, 0.2, 0.1], [False, False, True, True]), 0.0)
        self.assertEqual(T.auc([0.5, 0.5, 0.5, 0.5], [False, False, True, True]), 0.5)
        self.assertAlmostEqual(T.auc([0.1, 0.1, 0.2], [True, False, True]), 0.75)
        self.assertTrue(math.isnan(T.auc([0.1, 0.2], [True, True])))

    def test_calibration_splits_into_ten_bins_and_weighs_the_error_by_decisions(self):
        rows, ece = T.calibration([0.05, 0.15, 0.95, 1.0], [0.0, 1.0, 1.0, 1.0], np.array([0, 1, 1, 2]))
        self.assertEqual([row["decisions"] for row in rows], [1, 1, 0, 0, 0, 0, 0, 0, 0, 2])
        self.assertEqual([row["records"] for row in rows][0:2] + [rows[-1]["records"]], [1, 1, 2])
        self.assertEqual((rows[0]["bin"], rows[0]["predicted"], rows[0]["actual"]), ("0.0-0.1", 0.05, 0.0))
        self.assertAlmostEqual(rows[-1]["predicted"], 0.975)                # 预测 1.0 的落在最后一档
        self.assertAlmostEqual(rows[-1]["actual"], 1.0)
        self.assertAlmostEqual(ece, (0.05 + 0.85 + 2 * 0.025) / 4)

    def test_the_damage_control_reads_attack_against_health_and_armor(self):
        s = synthetic(2, minions=1)
        kinds = s.row_kinds()
        self.assertEqual((int(s.lengths()[0]), int(kinds[S.FIXED_ROWS + 1]), int(kinds[S.FIXED_ROWS + 2])), (22, 8, 9))
        s.num[:] = 0                                                       # num 是 [行, 16]：决定 0 从第 0 行起
        s.num[T.MY_HERO, 3], s.num[T.MY_HERO, 4] = 2, 30
        s.num[T.MY_WEAPON, 3] = 3
        s.num[T.MY_RESOURCE, 0] = 5
        s.num[T.THEIR_HERO, 3], s.num[T.THEIR_HERO, 4] = 4, 10
        s.num[T.THEIR_RESOURCE, 0] = 7
        s.num[S.FIXED_ROWS + 1, 3] = 6                                     # 我的随从行
        s.num[S.FIXED_ROWS + 2, 3] = 8                                     # 对方的随从行
        control = T.damage_controls(s, kinds, np.array([0]))
        self.assertEqual((control["win_now"][0], control["lose_soon"][0]), (6 + 3 - 10 - 7, 8 + 4 - 30 - 5))
        s.num[T.MY_WEAPON, 3], s.num[T.THEIR_WEAPON, 3] = 1, 9             # 武器攻击力取英雄行和武器行的较大者
        control = T.damage_controls(s, kinds, np.array([0]))
        self.assertEqual((control["win_now"][0], control["lose_soon"][0]), (6 + 2 - 10 - 7, 8 + 9 - 30 - 5))

    def test_the_fixed_win_rate_reads_finished_training_records_only_and_backs_off(self):
        train, held = baseline_records()
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", train + held, ARCH)
        s = S.load([self.tmp_path / "a.ls5"])
        first = len(train)
        self.assertEqual(s.record_seat().tolist(), [2] * (first + len(held)))
        base = T.FixedWinRate(s, np.arange(first))
        at = lambda record, which: 2 * record + which  # noqa: E731
        values = base(s, np.arange(s.decisions))
        board, druid = 15.5 / 20, 5 / 25
        self.assertEqual(base.total, [20.5, 45])                           # 没打完的那局不算
        self.assertEqual((values[at(first, 1)], values[at(first, 0)]), (board, board))    # (D1, Arch B, 我先手)：20 局，够
        self.assertEqual(values[at(first + 2, 1)], board)                 # 对方先手没有训练局：退到 (D1, Arch B)
        self.assertEqual(values[at(first + 5, 1)], druid)                 # (D1, Arch C) 对方先手：退到 (D1, Arch C)
        self.assertAlmostEqual(values[at(first + 6, 1)], 20.5 / 45)       # D9 的局：退到总体胜率
        self.assertEqual(values[at(first + 2, 0)], board)                 # 换牌按职业分组：Arch A、Arch B 都是 Warlock
        self.assertEqual(values[at(first + 5, 0)], druid)                 # Arch C 是 Mage
        everything = T.FixedWinRate(s, np.arange(first + len(held)))(s, np.arange(s.decisions))
        self.assertNotEqual(everything[at(first + 5, 1)], druid)          # 留出的局要是也进了表，数就变了

    @staticmethod
    def table(v2, others=(0.239, 0.2395)):
        def row(name, mine, records=300):
            return {"name": name, "records": records, "few": records < T.FEW, "decisions": records,
                    "sources": {"constant 0.5": {"brier": 0.25}, "fixed win rate": {"brier": 0.25}, "V": {"brier": others[0]},
                                "v1": {"brier": others[1]}, "v2": {"brier": mine}}}
        return {"models": [{"label": "V", "head_set": "value"}, {"label": "v1", "head_set": "v1"}, {"label": "v2", "head_set": "v2"}],
                "value": [row(name, v2) for name in ("all decisions", *T.STAGES)]
                         + [row("opponent Arch A", v2 + 0.02), row("opponent Arch B", 0.2, records=10), row("opponent Arch C", 0.2)],
                "calibration": {"v2": {"bins": [{"bin": "0.0-0.1", "records": 300, "predicted": 0.3, "actual": 0.32},
                                                {"bin": "0.9-1.0", "records": 5, "predicted": 0.95, "actual": 0.5}], "ece": 0.01}},
                "terminal": {"v2": {"win_now": {"auc": 0.9, "control auc": 0.6}, "lose_soon": {"auc": 0.5, "control auc": 0.7}}}}

    LINES = ["1 beats the fixed win-rate baseline by 0.01", "2 per opponent archetype", "3 calibration",
             "4 terminal and threat beat the damage-only control", "5 auxiliary heads do not hurt the value head"]

    def test_the_acceptance_lines_are_decided_from_the_table(self):
        lines = T.acceptance(self.table(0.235))["v2"]
        self.assertEqual(list(lines), self.LINES)
        self.assertTrue(lines[self.LINES[0]]["passed"])                    # 每个阶段都比基线低 0.015
        self.assertEqual(list(lines[self.LINES[0]]["by stage"]), ["all decisions", *T.STAGES])
        self.assertNotIn("passed", lines[self.LINES[1]])                   # 第二条是表本身：只列出来，不判
        self.assertEqual(lines[self.LINES[1]], {"groups": 3, "fewer than 200 records": ["opponent Arch B"],
                                                "worse than the baseline": ["opponent Arch A"]})
        self.assertEqual({key: value for key, value in lines[self.LINES[2]].items() if key != "worst bin gap"},
                         {"passed": True, "ece": 0.01, "bins counted": 1, "bins under 200 records": ["0.9-1.0"]})
        self.assertAlmostEqual(lines[self.LINES[2]]["worst bin gap"], 0.02)   # 不满 200 局的那一档不算
        self.assertEqual({head: row["passed"] for head, row in lines[self.LINES[3]].items()}, {"win_now": True, "lose_soon": False})
        self.assertTrue(lines[self.LINES[4]]["passed"])                    # 比 V 高 0.004 以内
        flat = T.acceptance(self.table(0.249, others=(0.24, 0.24)))["v2"]
        self.assertEqual((flat[self.LINES[0]]["passed"], flat[self.LINES[4]]["passed"]), (False, False))   # 只比基线低 0.001；比 V 高 0.009
        self.assertTrue(T.acceptance(self.table(0.235, others=(0.3, 0.3)))["v2"][self.LINES[4]]["passed"])
        self.assertEqual(list(T.acceptance(self.table(0.235))), ["v2"])    # V 和现状两个模型不判这五条

    def test_an_explicit_head_set_gets_its_acceptance_lines(self):
        """摘了路线头的六头是显式头集（头名加号相连）：五条验收线照表照样判（tracker 2.1 的待修项）。"""
        explicit = M.head_set_name(tuple(head for head in T.HEADS if head != "route"))
        self.assertEqual(explicit, "belief+keep+lose_soon+policy+value+win_now")
        table = self.table(0.235)
        table["models"].append({"label": "six", "head_set": explicit})
        for row in table["value"]:
            row["sources"]["six"] = dict(row["sources"]["v2"])
        table["calibration"]["six"] = copy.deepcopy(table["calibration"]["v2"])
        table["terminal"]["six"] = copy.deepcopy(table["terminal"]["v2"])
        lines = T.acceptance(table)
        self.assertEqual(list(lines), ["v2", "six"])                      # V 和 v1 照旧不判
        self.assertEqual(list(lines["six"]), self.LINES)
        self.assertTrue(lines["six"][self.LINES[0]]["passed"])
        self.assertNotIn("passed", lines["six"][self.LINES[1]])
        self.assertTrue(lines["six"][self.LINES[2]]["passed"])
        self.assertEqual({head: row["passed"] for head, row in lines["six"][self.LINES[3]].items()},
                         {"win_now": True, "lose_soon": False})
        self.assertTrue(lines["six"][self.LINES[4]]["passed"])

    def test_within_matchup_concordance_pairs_only_inside_a_matchup(self):
        # 两个阵各自把赢排在输前面（层内 1.0），池化的配对却跨阵：阵 a 整体高、阵 b 整体低，池化是 0.75
        strata = np.array(["a", "a", "b", "b"])
        self.assertEqual(E.within_matchup_concordance([0.9, 0.8, 0.2, 0.1], [1.0, 0.0, 1.0, 0.0], strata),
                         {"concordance": 1.0, "pairs": 2, "matchups": 2})
        self.assertEqual(E._pairwise_concordance(np.array([0.9, 0.8, 0.2, 0.1]), np.array([1.0, 0.0, 1.0, 0.0])), 0.75)
        self.assertEqual(E.within_matchup_concordance([0.8, 0.9, 0.1, 0.2], [1.0, 0.0, 1.0, 0.0], strata)["concordance"], 0.0)
        row = E.within_matchup_concordance([0.5, 0.5, 0.5], [1.0, 0.0, 1.0], ["a", "a", "b"])   # 全平是 0.5；只赢不输的阵不进
        self.assertEqual((row["concordance"], row["pairs"], row["matchups"]), (0.5, 1, 1))
        self.assertTrue(math.isnan(E.within_matchup_concordance([0.2], [1.0], ["a"])["concordance"]))

    def test_matchup_strata_and_the_table_s_within_matchup_and_ablation_columns(self):
        s = synthetic(240, games=12)
        s.first[:] = 1                                                  # 都是我先手：阵按（我方原型、对方原型）分
        s.winner[6], s.winner[7] = 2, 1                                 # 留出的局里同一个阵有赢有输（合成的局按局号奇偶定输赢）
        kinds = s.row_kinds()
        routes = routes_for(s)
        t = T.targets(s, routes)
        hold_game = T.holdout_mask(s.seed, 6, 3)
        idx = T.usable(s)[hold_game[s.game[T.usable(s)]]]
        self.assertEqual(sorted(set(E.matchup_strata(s, s.game[idx]))), ["Arch A|Arch A|1", "Arch B|Arch B|1", "Arch C|Arch C|1"])
        base = T.FixedWinRate(s, np.nonzero(~hold_game)[0])(s, idx)
        torch.manual_seed(5)
        model = small_model("v2")
        with small_rows():
            table = T.evaluate_models(s, kinds, idx, t, base, T.damage_controls(s, kinds, idx),
                                      [{"label": "v2", "head_set": "v2", "model": model}], CPU, routes, {})
        row = table["value"][0]
        self.assertEqual(row["sources"]["fixed win rate"]["within-matchup concordance"], 0.5)   # 阵内的基线是常数
        self.assertTrue(0.0 <= row["sources"]["v2"]["within-matchup concordance"] <= 1.0)
        self.assertEqual(set(table["within matchup"]), {"v2"})
        self.assertEqual(sorted(table["within matchup"]["v2"]), ["all decisions", "by stage"])
        self.assertGreater(table["within matchup"]["v2"]["all decisions"]["pairs"], 0)
        self.assertEqual(set(row["identity ablation"]), {"v2"})
        self.assertEqual(set(row["identity ablation"]["v2"]), set(E.ABLATIONS))
        for name, scores in row["identity ablation"]["v2"].items():
            self.assertEqual((scores["decisions"], 0.0 <= scores["brier"] <= 1.0), (row["decisions"], True))
        # 消融列和审计的摘法一致：候选行按种类作废（种类 12）算出来的价值，和 drop_identity 按位置摘的一样
        p = E.predict_without_identity(model, s, kinds, idx, CPU, t, 64, "opponent")
        audit = []
        for part in T.iterate(s, kinds, idx, 64, CPU, t):
            ten = dict(part.tensors)
            rows = ten["kind"] == S.CANDIDATE_KIND
            ten["deck"] = torch.where(rows, torch.full_like(ten["deck"], -1), ten["deck"])
            ten["valid"] = torch.where(rows, torch.zeros_like(ten["valid"]), ten["valid"])
            dv = ten["deck_valid"].clone()
            dv[:, 1:] = 0
            ten["deck_valid"] = dv
            with torch.no_grad():
                audit.append(dict(zip(model.output_names, model(**ten)))["value"].numpy())
        self.assertTrue(np.allclose(p, np.concatenate(audit), atol=1e-6))

    def test_the_table_holds_every_section_side_by_side(self):
        s = synthetic(240, games=12)
        kinds = s.row_kinds()
        routes = routes_for(s)
        t = T.targets(s, routes)
        hold_game = T.holdout_mask(s.seed, 6, 3)                           # 种子 mod 6 < 3：局 0、1、5、6、7、11 留出（三个对手都有）
        usable = T.usable(s)
        idx = usable[hold_game[s.game[usable]]]
        base = T.FixedWinRate(s, np.nonzero(~hold_game)[0])(s, idx)
        controls = T.damage_controls(s, kinds, idx)
        torch.manual_seed(12)
        models = [{"label": label, "head_set": label, "model": small_model(label)} for label in ("value", "v1", "v2")]
        with small_rows():
            table = T.evaluate_models(s, kinds, idx, t, base, controls, models, CPU, routes, {})
        self.assertEqual(([m["label"] for m in table["models"]], table["models"][2]["outputs"]), (["value", "v1", "v2"], list(OUTPUTS)))
        self.assertEqual([row["name"] for row in table["value"]],
                         ["all decisions", *T.STAGES, "opponent Arch A", "opponent Arch B", "opponent Arch C"])
        self.assertEqual((table["value"][0]["records"], table["value"][0]["decisions"]), (6, 120))
        self.assertEqual(set(table["value"][0]["sources"]), {"constant 0.5", "fixed win rate", "value", "v1", "v2"})
        self.assertEqual(set(table["calibration"]), {"value", "v1", "v2"})
        self.assertEqual(sorted(table["calibration"]["v2"]), ["bins", "by archetype", "ece"])
        bins = table["calibration"]["v2"]["bins"]
        self.assertEqual((len(bins), bins[0]["bin"], bins[-1]["bin"]), (10, "0.0-0.1", "0.9-1.0"))
        self.assertEqual(sum(b["decisions"] for b in bins), 120)
        self.assertEqual(sorted(table["calibration"]["v2"]["by archetype"]), ARCH["names"])
        self.assertEqual(table["terminal"]["value"], {})
        self.assertEqual(set(table["terminal"]["v2"]), {"win_now", "lose_soon"})
        self.assertEqual(sorted(table["terminal"]["v2"]["win_now"]), ["at least 0.8", "auc", "brier", "control auc", "decisions", "labelled", "positives"])
        self.assertEqual(set(table["route"]), {"v2"})
        self.assertEqual((table["route"]["v2"]["records"], len(table["route"]["v2"]["classes"])), (2, 2))   # 留出的赢局：0、6 号，各一类
        self.assertEqual(sorted(table["route"]["v2"]["classes"][0]), ["cards", "class", "deck", "mean turns", "predicted right", "records"])
        self.assertEqual(set(table["belief"]), {"v2"})
        belief = table["belief"]["v2"]
        self.assertEqual((sorted(belief), list(belief["by stage"]), sorted(belief["by archetype"])),
                         (["all", "by archetype", "by stage", "candidate order"], list(T.STAGES), ARCH["names"]))
        self.assertEqual(sorted(belief["all"]), ["baseline log loss", "baseline top-1", "decisions", "locked right", "locked share", "log loss", "top-1"])
        self.assertEqual(belief["candidate order"]["decisions"], len(idx))
        self.assertLess(belief["candidate order"]["max probability difference"], 1e-6)
        self.assertEqual(set(table["policy"]), {"v1", "v2"})
        self.assertEqual((table["policy"]["v2"]["agreement"]["decisions"], table["policy"]["v2"]["mulligan"]["decisions"]), (100, 20))
        self.assertEqual(table["policy"]["v2"]["by stage"][T.STAGES[0]]["decisions"], 20)   # 换牌决定只在局号 % 4 == 0 的局里
        self.assertEqual(table["unseen"]["v2"]["share"], 1.0)              # 没标过见过的卡：每个决定都带没见过的卡
        self.assertEqual(sorted(table["unseen"]["v2"]["by archetype"]), ARCH["names"])
        self.assertEqual(list(T.acceptance(table)), ["v2"])
        # 打印要留出那一节的记录（evaluate 命令添上）：命令行的测试里看它印出来的表。

    def test_candidate_order_detects_a_model_that_picks_the_first_row(self):
        class FirstRow(torch.nn.Module):
            output_names = ("belief",)

            def forward(self, deck_valid, **_):
                scores = torch.zeros_like(deck_valid[:, 1:])
                scores[:, 0] = 1
                return (scores,)

        s = synthetic(12, games=2)
        # 候选只有两个，正确原型总在第一个位置。正好两个可以保证重排后首行是另一个原型。
        s.their_arch[:] = 0
        s.deck[s.start[:-1, None] + np.arange(S.CANDIDATE_START + 2, S.FIXED_ROWS)] = -1
        t = T.targets(s)
        kinds = s.row_kinds()
        idx = np.arange(s.decisions)
        model = FirstRow()
        with small_rows():
            p = B.predict(model, s, kinds, idx, CPU, batch=5, t=t)
            report = E._candidate_order(model, s, kinds, idx, CPU, t, 5, p["belief"])
        self.assertEqual(report, {"decisions": 12, "seed": 0, "original top-1": 1.0, "shuffled top-1": 0.0,
                                  "original first row top-1": 1.0, "shuffled first row top-1": 0.0,
                                  "changed predictions": 12, "max probability difference": 1.0})

    def test_owner_like_samples_without_candidate_rows_get_an_empty_belief_table(self):
        """真实对局转出的样本没有候选原型段：belief 是合法的空表，evaluate 与打印都不断（round-5 owner 评估踩过 KeyError）。"""
        s = synthetic(240, games=12)
        fixed = np.arange(S.CANDIDATE_START, S.CANDIDATE_START + 8)
        s.deck[np.minimum(s.start[:, None] + fixed[None, :], s.rows - 1)] = -1   # 摘掉候选段：没有任何行带着对方原型
        self.assertFalse(T.targets(s, routes_for(s)).has_belief.any())
        kinds, routes = s.row_kinds(), routes_for(s)
        t = T.targets(s, routes)
        hold_game = T.holdout_mask(s.seed, 6, 3)
        idx = T.usable(s)[hold_game[s.game[T.usable(s)]]]
        base = T.FixedWinRate(s, np.nonzero(~hold_game)[0])(s, idx)
        torch.manual_seed(12)
        with small_rows():
            table = T.evaluate_models(s, kinds, idx, t, base, T.damage_controls(s, kinds, idx),
                                      [{"label": "v2", "head_set": "v2", "model": small_model("v2")}], CPU, routes, {})
        self.assertEqual(table["belief"]["v2"], {"all": None, "by stage": {}, "by archetype": {}, "candidate order": {"decisions": 0}})
        table["held out"] = {"seeds": 6, "records": 6, "decisions": int(len(idx)), "train seeds": 6, "train records": 6}
        table["split"] = {"mod": 6, "below": 3, "from checkpoints": False}
        table["dropped"] = {"over 512 actions": 0, "over 171 rows": 0}
        table["acceptance"] = T.acceptance(table)
        table["samples"] = "owner-like"
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            E.print_evaluation(table)
        self.assertIn("belief (信念) v2", out.getvalue())


@unittest.skipIf(torch is None, MISSING)
class CommandLine(LeagueCase):
    """命令行：fit 按种子切、写检查点和它的记录；evaluate 把几个检查点并排。"""

    FLAGS = ["--batch", "64", "--device", "cpu"]

    def test_fit_trains_splits_by_seed_and_writes_the_checkpoint_and_its_record(self):
        data = frozen_samples(self.tmp_path / "samples")
        out = self.tmp_path / "fit" / "v2"
        with small_rows(), quiet() as printed:
            code = T.main(["fit", "--out", str(out), "--corpus", str(data), "--size", "S", "--epochs", "2", *self.FLAGS])
        self.assertEqual(code, 0)
        text = printed.getvalue()
        self.assertIn("holdout rule: splitmix64(seed) mod 2 < 1", text)
        self.assertIn("epoch 2/2", text)
        self.assertTrue(out.with_suffix(".pt").is_file() and out.with_suffix(".json").is_file())
        self.assertEqual(out.with_suffix(".onnx").is_file(), onnx is not None)     # 系统 Python 没有 onnx：只写检查点
        summary = json.loads(out.with_suffix(".json").read_text(encoding="utf-8"))
        self.assertEqual(summary["heads"], list(T.HEADS))
        self.assertEqual(summary["outputs"], list(OUTPUTS))
        self.assertEqual(summary["split"], {"mod": 2, "below": 1, "rule": "hash"})
        self.assertEqual((summary["fit"]["epochs run"], summary["fit"]["epoch cap"], summary["fit"]["init"]), (2, 2, None))
        self.assertEqual(summary["data"]["records"], 40)
        # 哈希规则在这 20 个种子上的实际切分（36/44，不再像 mod 2/1 那样正好对半）。
        self.assertEqual((summary["data"]["trained decisions"], summary["data"]["held-out decisions"]), (36, 44))
        saved = T.read_checkpoint(out.with_suffix(".pt"))
        self.assertEqual(saved["split"], {"mod": 2, "below": 1, "fraction": 0.5, "rule": "hash"})
        self.assertEqual((saved["card_ids"], saved["arch_names"]), (VOCAB, ARCH["names"]))
        self.assertEqual(saved["trained"], sorted(T.HEADS))
        self.assertEqual(saved["weights"], {head: T.DEFAULT_WEIGHTS[head] for head in T.HEADS})
        self.assertEqual((saved["fit"]["size"], saved["route"]["classes"], saved["fit"]["stopped early"]), ("S", M.ROUTE_CLASSES, False))
        self.assertEqual((saved["fit"]["buckets"], saved["fit"]["tf32"], saved["fit"]["prefetch"]), (False, False, True))   # 预取缺省开、分桶缺省关；TF32 只在 cuda 上算开
        self.assertTrue(Path(saved["fit"]["cache"]).resolve().is_relative_to(Path(os.environ["SOLOSTONE_SAMPLE_CACHE"]).resolve()))   # 记下样本是从哪份缓存来的
        self.assertIn("sampling: batches in the shuffled order; TF32 off; prefetch on;", text)
        self.assertEqual(summary["fit"]["identity dropout"], 0.0)                         # 身份 dropout 缺省关
        self.assertIn("; identity dropout 0; value head two-hot (17 bins, cross-entropy loss)\n", text)
        if onnx is not None:
            props = {prop.key: prop.value for prop in onnx.load(str(out.with_suffix(".onnx"))).metadata_props}
            self.assertEqual((props["card_vocab"].split("\n"), props["arch_vocab"].split("\n"), props["route_classes"]), (VOCAB, ARCH["names"], "4"))
            self.assertEqual(json.loads(props["route_centres"])["classes"], M.ROUTE_CLASSES)

    def test_planning_windows_and_original_deck_mask(self):
        model = Net(len(SVOCAB), dim=8, heads=2, layers=1, decks=3, head_set="plan").eval()
        self.assertEqual(M.head_set_name(model.heads), "plan")
        s = synthetic(8, games=4)
        x = next(iter(T.iterate(s, s.row_kinds(), np.arange(8), 8, CPU, T.targets(s)))).tensors
        x["kind"][:, -2:] = 10
        x["num"][:, -2:, 0] = torch.tensor([1., 8.])
        x["valid"][:, -2:] = 1
        own = torch.tensor([True, False] * 4)
        y = M.drop_identity(x, ~own, own)
        self.assertTrue((y["valid"][:, -2] == 1).all())
        self.assertTrue(torch.equal(y["valid"][:, -1].bool(), ~own))
        with torch.no_grad():
            now, loss, near, later = dict(zip(model.output_names, model(**x)))["horizon"].unbind(1)
        self.assertTrue(((now <= near) & (near <= later) & (later + loss <= 1.000001)).all())

    def test_planning_fit_and_export(self):
        data = frozen_samples(self.tmp_path / "samples")
        out = self.tmp_path / "fit" / "plan"
        with small_rows(), quiet():
            self.assertEqual(T.main(["fit", "--out", str(out), "--corpus", str(data), "--heads", "plan",
                                     "--size", "S", "--epochs", "1", *self.FLAGS]), 0)
        summary = json.loads(out.with_suffix(".json").read_text(encoding="utf-8"))
        self.assertEqual(summary["outputs"], ["logits", "value", "belief", "horizon", "unseen"])
        self.assertEqual(summary["routes"], {})
        self.assertIn("horizon", summary["fit"]["held-out result"])
        self.assertEqual(summary["fit"]["admission"]["mode"], "strict")
        table = out.with_suffix(".table.json")
        with small_rows(), quiet():
            self.assertEqual(T.main(["evaluate", "--models", str(out.with_suffix(".pt")), "--corpus", str(data),
                                     "--out", str(table), "--device", "cpu"]), 0)
        result = json.loads(table.read_text(encoding="utf-8"))
        self.assertEqual(result["corpus_sha256"], summary["fit"]["corpus_sha256"])
        self.assertEqual(result["horizon"]["plan"]["decisions"], summary["fit"]["held-out result"]["horizon"]["decisions"])

    def test_fit_continues_from_a_checkpoint_and_drops_a_zero_weight_head(self):
        data = frozen_samples(self.tmp_path / "samples")
        first = self.tmp_path / "fit" / "v2"
        with small_rows(), quiet():
            self.assertEqual(T.main(["fit", "--out", str(first), "--corpus", str(data), "--size", "S", "--epochs", "1", *self.FLAGS]), 0)
            again = self.tmp_path / "fit" / "again"
            self.assertEqual(T.main(["fit", "--out", str(again), "--corpus", str(data), "--size", "S", "--epochs", "1", "--init",
                                     str(first.with_suffix(".pt")), "--weights", "route=0", "--buckets", "--no-tf32", "--no-prefetch",
                                     "--identity-dropout", "0.3", *self.FLAGS]), 0)
        summary = json.loads(again.with_suffix(".json").read_text(encoding="utf-8"))
        kept = [head for head in T.HEADS if head != "route"]
        self.assertEqual(summary["fit"]["init"], str(first.with_suffix(".pt")))
        self.assertEqual(summary["fit"]["identity dropout"], 0.3)                        # 开关记进训练记录；张量和头集照旧
        self.assertEqual(sorted(T.read_checkpoint(again.with_suffix(".pt"))["state"]), sorted(T.read_checkpoint(first.with_suffix(".pt"))["state"]))
        self.assertEqual((summary["fit"]["buckets"], summary["fit"]["tf32"], summary["fit"]["prefetch"]), (True, False, False))   # 三个开关都记下
        self.assertEqual((summary["heads"], summary["outputs"]), (kept, [name for name in OUTPUTS if name != "route"]))
        self.assertEqual(T.read_checkpoint(again.with_suffix(".pt"))["trained"], sorted(kept))
        pair = self.tmp_path / "fit" / "pair"
        with small_rows(), quiet():
            self.assertEqual(T.main(["fit", "--out", str(pair), "--corpus", str(data), "--size", "S", "--heads", "value+belief",
                                     "--epochs", "1", *self.FLAGS]), 0)
        self.assertEqual(json.loads(pair.with_suffix(".json").read_text(encoding="utf-8"))["outputs"], ["value", "belief", "unseen"])

    def test_fit_stops_when_the_held_out_brier_stops_improving(self):
        data = frozen_samples(self.tmp_path / "samples")
        out = self.tmp_path / "fit" / "flat"
        with small_rows(), quiet() as printed:
            self.assertEqual(T.main(["fit", "--out", str(out), "--corpus", str(data), "--size", "S", "--lr", "0", "--epochs", "10",
                                     "--patience", "2", *self.FLAGS]), 0)
        self.assertIn("stopped early", printed.getvalue())
        record = T.read_checkpoint(out.with_suffix(".pt"))["fit"]
        # 学习率是 0：每一轮的留出 Brier 一模一样，第 1 轮最好，第 2、3 轮没进步就停。
        self.assertEqual((record["epochs run"], record["best epoch"], record["stopped early"], record["epoch cap"], record["patience"]),
                         (3, 1, True, 10, 2))
        self.assertEqual([row["epoch"] for row in record["history"]], [1, 2, 3])

    def test_fit_refuses_what_it_cannot_do(self):
        data = frozen_samples(self.tmp_path / "samples")
        out = self.tmp_path / "fit" / "v2"
        with small_rows(), quiet():
            self.assertEqual(T.main(["fit", "--out", str(out), "--corpus", str(data), "--size", "S", "--epochs", "1", *self.FLAGS]), 0)
            with self.assertRaisesRegex(ValueError, "matching --size"):
                T.main(["fit", "--out", str(self.tmp_path / "fit" / "m"), "--corpus", str(data), "--size", "M", "--epochs", "1",
                        "--init", str(out.with_suffix(".pt")), *self.FLAGS])
            with self.assertRaisesRegex(ValueError, "no value head"):
                T.main(["fit", "--out", str(self.tmp_path / "fit" / "p"), "--corpus", str(data), "--size", "S", "--heads", "policy+keep",
                        "--epochs", "1", *self.FLAGS])
        with quiet(), self.assertRaisesRegex(ValueError, "between 0 and 1"):
            T.main(["freeze", "--out", str(self.tmp_path / "x"), "--samples", str(self.tmp_path / "samples"),
                    "--holdout-frac", "1.0"])
        with quiet(), self.assertRaisesRegex(ValueError, r"outside \[0, 1\]"):
            T.main(["fit", "--out", str(self.tmp_path / "fit" / "y"), "--corpus", str(data), "--identity-dropout", "1.5", "--epochs", "1",
                    "--device", "cpu"])

    def test_evaluate_puts_the_checkpoints_side_by_side_on_the_held_out_seeds(self):
        data = write_seeded(self.tmp_path / "samples")
        s = S.load([data / "a.ls5", data / "b.ls5"])
        routes = routes_for(s)
        paths = []
        for label in ("V", "v1", "v2"):
            torch.manual_seed(1)
            model = Net(len(VOCAB), dim=8, heads=2, layers=1, decks=3, head_set={"V": "value", "v1": "v1", "v2": "v2"}[label])
            paths.append(self.tmp_path / f"{label}.pt")
            T.save_model(model, paths[-1], VOCAB, ARCH["names"], split={"mod": 10, "below": 1}, route=routes.to_json(VOCAB))
        table = self.tmp_path / "table.json"
        with small_rows(), quiet() as printed:
            self.assertEqual(T.main(["evaluate", "--models", *map(str, paths), "--samples", str(data), "--out", str(table)]), 0)
        self.assertIn("fixed win rate", printed.getvalue())
        result = json.loads(table.read_text(encoding="utf-8"))
        self.assertEqual(([m["label"] for m in result["models"]], [m["head_set"] for m in result["models"]]), (["V", "v1", "v2"], ["value", "v1", "v2"]))
        self.assertEqual(result["held out"]["seeds"], 2)
        self.assertEqual(result["split"], {"mod": 10, "below": 1, "rule": "mod", "from checkpoints": True})
        self.assertEqual(list(result["acceptance"]), ["v2"])
        self.assertEqual(sorted(result["line"]), ["seat 1", "seat 2"])
        self.assertEqual(sorted(result["within matchup"]), ["V", "v1", "v2"])       # 层内配对和身份消融列三个带价值头的模型都有
        self.assertEqual(set(result["value"][0]["identity ablation"]["v2"]), set(E.ABLATIONS))
        self.assertIn("within-matchup concordance (层内配对)", printed.getvalue())
        T.save_model(model, self.tmp_path / "other.pt", VOCAB, ARCH["names"], split={"mod": 5, "below": 1})
        with quiet(), self.assertRaisesRegex(ValueError, "different holdout splits"):
            T.main(["evaluate", "--models", str(paths[0]), str(self.tmp_path / "other.pt"), "--samples", str(data)])


@unittest.skipIf(torch is None, MISSING)
class WinAndLoss(LeagueCase):
    """怎么赢的、怎么输的（winloss.py）：出过剑、恩佐斯上过场、恩佐斯弃掉了，各是每局统计里的第 3、4、7 个。
    这里的样本文件沿用 winloss.py 认的名字 shard<i>of6-<种子>-seat<n>.ls5（内容是格式 5；winloss 按这个扩展名找文件）。"""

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
        write_samples(self.tmp_path / "shard0of6-7-seat1.ls5", VOCAB, "shard0of6-7", [won_by_sword, lost_early])
        write_samples(self.tmp_path / "shard0of6-7-seat2.ls5", VOCAB, "shard0of6-7", [unfinished])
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
    """导出的 ONNX：13 个输入照旧、输出是头集里的头、词表和路线类数在元数据里；对拍；proof 用的 fixture。"""

    @staticmethod
    def inputs():
        """一份局面：5 行状态（卡 0、3、7 见过，9 没见过）、2 个动作，其余补空；画像给第 0、1、2 份。"""
        rows, acts = M.STATE_ROWS, M.ACTION_ROWS
        card = np.array([[0, 3, 7, 9, -1] + [-1] * (rows - 5)], dtype=np.int64)
        card2 = np.array([[3, -1, -1, -1, -1] + [-1] * (rows - 5)], dtype=np.int64)
        deck = np.full((1, rows), -1, dtype=np.int64)
        num = np.arange(rows * 16, dtype=np.float32).reshape(1, rows, 16) - 130000
        kind = np.array([[0, 1, 7, 10, 10] + [0] * (rows - 5)], dtype=np.int64)
        valid = np.array([[1] * 5 + [0] * (rows - 5)], dtype=np.float32)
        a_card = np.full((1, acts), -1, dtype=np.int64)
        a_card[0, :2] = [3, 0]
        a_card2 = np.full((1, acts), -1, dtype=np.int64)
        a_num = np.arange(acts * 16, dtype=np.float32).reshape(1, acts, 16) / 8.0 - 50.0
        a_valid = np.array([[1] * 2 + [0] * (acts - 2)], dtype=np.float32)
        deck_num = np.arange(9 * 52, dtype=np.float32).reshape(1, 9, 52) / 7.0
        deck_valid = np.array([[1, 1, 1] + [0] * 6], dtype=np.float32)
        return dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid, a_card=a_card, a_card2=a_card2, a_num=a_num,
                    a_valid=a_valid, is_action=a_valid.copy(), deck_num=deck_num, deck_valid=deck_valid)

    @staticmethod
    def torch_outputs(model, arrays):
        with torch.no_grad():
            return [value.numpy() for value in model(**{key: torch.from_numpy(value) for key, value in arrays.items()})]

    def test_the_onnx_file_agrees_with_torch_and_carries_the_vocabularies(self):
        torch.manual_seed(2)
        model = Net(len(VOCAB), dim=16, heads=2, layers=2, decks=len(ARCH["names"])).eval()
        model.mark_seen(torch.tensor([0, 3, 7]))
        path = self.tmp_path / "tiny.onnx"
        export(model, path, card_vocab=VOCAB, arch_vocab=ARCH["names"], metadata={"route_centres": '{"classes": 4}'})
        loaded = onnx.load(str(path))
        self.assertEqual([i.name for i in loaded.graph.input], list(INPUTS))
        self.assertEqual([o.name for o in loaded.graph.output], list(OUTPUTS))
        session = onnxruntime.InferenceSession(str(path), providers=["CPUExecutionProvider"])
        arrays = self.inputs()
        expected = self.torch_outputs(model, arrays)
        got = session.run(list(OUTPUTS), arrays)
        for name, a, b in zip(OUTPUTS, expected, got):
            np.testing.assert_allclose(a, b, atol=1e-5, err_msg=name)
        self.assertEqual([list(o.shape) for o in got], [[1, 512], [1], [1], [1], [1, 10], [1, 8], [1, 4], [1]])
        self.assertEqual([o.type for o in session.get_outputs()], ["tensor(float)"] * 7 + ["tensor(int64)"])
        self.assertEqual(int(got[7][0]), 1)                                  # 序号 9（card 里）没见过；动作行里的都见过
        self.assertTrue(np.isfinite(got[0][0, :2]).all())                    # 前 2 个动作有分（logits 与动作行一一对齐）
        self.assertTrue((got[0][0, 2:] < -1e8).all())                        # 不是动作的位置是 -1e9
        self.assertTrue((got[5][0, 3:] == 0).all())                          # 不是候选的行信念是 0
        self.assertAlmostEqual(float(got[5][0].sum()), 1.0, places=5)
        # 补的空行换成别的卡，指针的分数和 unseen 不变（补的行在注意力里是掩掉的）。
        other = dict(arrays)
        for key in ("card", "card2", "a_card", "a_card2"):
            other[key] = arrays[key].copy()
        other["card"][0, 5:], other["card2"][0, 5:] = 0, 1
        other["a_card"][0, 2:], other["a_card2"][0, 2:] = 2, 4
        padded = session.run(["logits", "unseen"], other)
        np.testing.assert_allclose(padded[0], got[0], atol=1e-5)
        self.assertEqual(int(padded[1][0]), 1)
        bigger = session.run(list(OUTPUTS), {key: np.concatenate([value, value]) for key, value in arrays.items()})   # 批的大小不定
        np.testing.assert_allclose(bigger[0][1], got[0][0], atol=1e-5)
        # 元数据：C# 建会话时核对词表的三条，加路线类数、头集、输出名和路线聚类。
        props = {prop.key: prop.value for prop in loaded.metadata_props}
        self.assertEqual(sorted(props), ["arch_vocab", "card_vocab", "deck_profile_len", "head_set", "outputs", "route_centres", "route_classes"])
        self.assertEqual(props["card_vocab"].split("\n"), VOCAB)
        self.assertEqual(props["arch_vocab"].split("\n"), ARCH["names"])
        self.assertEqual((props["deck_profile_len"], props["route_classes"], props["route_centres"]), ("52", "4", '{"classes": 4}'))
        self.assertEqual((props["head_set"], props["outputs"].split("\n")), ("v2", list(OUTPUTS)))   # 头集是名字：验收线靠它认 v2

    def test_every_head_set_keeps_the_thirteen_inputs_and_exports_its_heads_in_order(self):
        for name, heads in HEAD_SETS.items():
            torch.manual_seed(10)
            model = Net(len(VOCAB), dim=8, heads=2, layers=1, decks=3, head_set=heads).eval()
            path = self.tmp_path / f"{name}.onnx"
            export(model, path, card_vocab=VOCAB, arch_vocab=ARCH["names"])
            loaded = onnx.load(str(path))
            self.assertEqual([i.name for i in loaded.graph.input], list(INPUTS), name)      # 没有策略头也是 13 个
            self.assertEqual([o.name for o in loaded.graph.output], list(model.output_names), name)
            props = {prop.key: prop.value for prop in loaded.metadata_props}
            self.assertEqual((props["head_set"], props["route_classes"], props["deck_profile_len"]), (name, "4", "52"))
            self.assertEqual(props["outputs"].split("\n"), list(model.output_names))
            arrays = T.bench_feeds(np.random.default_rng(5), 3, len(VOCAB), len(ARCH["names"]))
            expected = self.torch_outputs(model, arrays)
            got = onnxruntime.InferenceSession(str(path), providers=["CPUExecutionProvider"]).run(None, arrays)
            self.assertEqual(len(got), len(expected), name)
            for a, b in zip(expected, got):
                np.testing.assert_allclose(a, b, atol=1e-4)

    def test_parity_passes_on_random_real_and_dump_inputs_and_refuses_a_changed_dump(self):
        write_samples(self.tmp_path / "a.ls5", VOCAB, "shard0", two_games(), ARCH)
        torch.manual_seed(3)
        model = Net(len(VOCAB), dim=16, heads=2, layers=2, decks=len(ARCH["names"])).eval()
        weights = self.tmp_path / "tiny.pt"
        T.save_model(model, weights, VOCAB, ARCH["names"])
        export(model, weights.with_suffix(".onnx"), card_vocab=VOCAB, arch_vocab=ARCH["names"])
        rng = np.random.default_rng(4)
        lines = []
        for n_hand, n_actions in ((3, 2), (4, 0), (0, 5)):
            rows = S.FIXED_ROWS + S.ACTIVATION_ROWS + n_hand
            card, card2 = rng.integers(-1, len(VOCAB), (1, M.STATE_ROWS)), rng.integers(-1, len(VOCAB), (1, M.STATE_ROWS))
            deck = np.full((1, M.STATE_ROWS), -1, dtype=np.int64)
            num = rng.integers(-2, 16000, (1, M.STATE_ROWS, S.WIDTH)).astype(np.float32)
            kind = np.zeros((1, M.STATE_ROWS), dtype=np.int64)
            kind[0, :rows] = S.row_kinds(np.arange(rows), n_hand, 0, 0, 0)
            valid, a_valid, action = (np.zeros((1, M.STATE_ROWS if name == "valid" else M.ACTION_ROWS), dtype=np.float32)
                                      for name in ("valid", "a_valid", "action"))
            valid[0, :rows] = 1
            valid[0, :rows][(kind[0, :rows] == S.CANDIDATE_KIND) & (deck[0, :rows] < 0)] = 0   # 候选行没有原型不进网络
            a_card = np.full((1, M.ACTION_ROWS), -1, dtype=np.int64)
            a_card2 = np.full((1, M.ACTION_ROWS), -1, dtype=np.int64)
            a_card[0, :n_actions] = rng.integers(-1, len(VOCAB), n_actions)
            a_card2[0, :n_actions] = rng.integers(-1, len(VOCAB), n_actions)
            a_num = rng.integers(-2, 16000, (1, M.ACTION_ROWS, S.WIDTH)).astype(np.float32)
            a_valid[0, :n_actions] = 1
            action[0, :n_actions] = 1
            deck_num = rng.integers(0, 900, (1, 9, S.PROFILE_LEN)).astype(np.float32)   # 画像随 dump 一起写：两边吃同一份输入
            deck_valid = np.array([[1, 1, 0, 1, 0, 0, 0, 0, 0]], dtype=np.float32)
            card[0, rows:], card2[0, rows:] = -1, -1
            num[0, rows:] = 0                              # 补的空行照模拟器的摆法
            arrays = dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid, a_card=a_card, a_card2=a_card2,
                          a_num=a_num, a_valid=a_valid, is_action=action, deck_num=deck_num, deck_valid=deck_valid)
            out = dict(zip(OUTPUTS, self.torch_outputs(model, arrays)))
            lines.append(json.dumps(dict(
                Card=card[0, :rows].tolist(), Card2=card2[0, :rows].tolist(), Deck=deck[0, :rows].tolist(),
                Num=num[0, :rows].astype(int).tolist(), Hand=n_hand, Mine=0, Theirs=0, Counts=0,
                ActionCard=a_card[0, :n_actions].tolist(), ActionCard2=a_card2[0, :n_actions].tolist(),
                ActionNum=a_num[0, :n_actions].astype(int).tolist(),
                DeckProfiles=deck_num[0].tolist(), DeckValid=deck_valid[0].tolist(),
                logits=np.round(out["logits"][0, :n_actions], 6).tolist(),
                value=round(float(out["value"][0]), 6), win_now=round(float(out["win_now"][0]), 6),
                lose_soon=round(float(out["lose_soon"][0]), 6), keep=np.round(out["keep"][0], 6).tolist(),
                belief=np.round(out["belief"][0], 6).tolist(), route=np.round(out["route"][0], 6).tolist())))
        dump = self.tmp_path / "dump.jsonl"
        dump.write_text("dumped 3 decisions\n" + "\n".join(lines) + "\n", encoding="utf-8")
        with quiet() as printed:
            # 给 <前缀>.pt 也行：读同名的 .onnx；--samples 再拿真实文件里前 3 个决定比一遍。
            code = T.main(["parity", "--model", str(weights), "--dump", str(dump), "--samples", str(self.tmp_path), "--limit", "3"])
        self.assertEqual(code, 0)
        first = printed.getvalue().splitlines()[0]
        self.assertTrue(first.startswith("parity: ") and first.endswith("; dump decisions 3; ok"), first)
        for part in ("random batch: logits onnx against torch", "real batch: value onnx against torch", "keep torch against the simulator"):
            self.assertIn(part, first)
        report = json.loads(printed.getvalue().split("RESULT ")[1])
        self.assertEqual((report["real decisions"], report["onnx batches"]), (3, 2))
        valid = json.loads(lines[0])
        for bad in ("no decisions", json.dumps(dict(valid, value=float("nan"))),
                    json.dumps({k: v for k, v in valid.items() if k != "DeckProfiles"}),
                    json.dumps(dict(valid, Card2=[0])),
                    json.dumps({k: v for k, v in valid.items() if k != "value"}),
                    json.dumps(dict(valid, logits=[0] * (len(valid["ActionCard"]) + 1)))):
            dump.write_text(bad, encoding="utf-8")
            with quiet(), self.assertRaises(ValueError):
                T.main(["parity", "--model", str(weights), "--dump", str(dump)])
        with quiet(), self.assertRaises(ValueError):
            T.main(["parity", "--model", str(weights), "--samples", str(self.tmp_path), "--limit", "0"])
        changed = json.loads(lines[0])
        changed["value"] = round(changed["value"] + 0.01, 6)
        dump.write_text("\n".join([json.dumps(changed)] + lines[1:]), encoding="utf-8")
        with quiet() as printed:
            code = T.main(["parity", "--model", str(weights.with_suffix("")), "--dump", str(dump)])
        self.assertEqual(code, 1)
        self.assertTrue(printed.getvalue().splitlines()[0].endswith("FAILED"))

    def test_the_fixture_builds_every_head_set_takes_thirteen_inputs_and_runs(self):
        from league.train import fixture as FX
        self.assertEqual(({key: set(value) for key, value in FX.HEAD_SETS.items()}, FX.ROUTE_CLASSES),
                         ({key: set(value) for key, value in HEAD_SETS.items()}, M.ROUTE_CLASSES))
        cards, archs = self.tmp_path / "cards.txt", self.tmp_path / "archs.txt"
        cards.write_text("\n".join(VOCAB) + "\n\n", encoding="utf-8")
        archs.write_text("\n".join(ARCH["names"]) + "\n", encoding="utf-8")
        default = Path(__file__).resolve().parent / "data" / "tiny-evaluator.onnx"      # 仓库里那一份：测试不碰它
        untouched = (default.stat().st_mtime_ns, default.stat().st_size) if default.exists() else None
        for name, heads in HEAD_SETS.items():
            out = self.tmp_path / f"tiny-evaluator-{name}.onnx"
            with quiet():
                # main 照 sys.argv 的规矩：第一个参数是程序名，不给就会把输出路径当成程序名、写回默认的那一份。
                self.assertEqual(FX.main(["fixture.py", str(out), "--heads", name, "--card-vocab", str(cards), "--arch-vocab", str(archs)]), 0)
            self.assertTrue(out.is_file(), name)
            built = onnx.load(str(out))
            self.assertEqual([i.name for i in built.graph.input], list(INPUTS), name)
            self.assertEqual([o.name for o in built.graph.output], [n for n in OUTPUTS if n == "unseen" or n in {M.HEAD_OUTPUTS[h] for h in heads}], name)
            props = {prop.key: prop.value for prop in built.metadata_props}
            self.assertEqual((props["card_vocab"].split("\n"), props["arch_vocab"].split("\n")), (VOCAB, ARCH["names"]))
            self.assertEqual((props["deck_profile_len"], props["route_classes"], props["head_set"]), ("52", "4", name))
            self.assertEqual(props["outputs"].split("\n"), [o.name for o in built.graph.output])
        session = onnxruntime.InferenceSession(str(self.tmp_path / "tiny-evaluator-v2.onnx"), providers=["CPUExecutionProvider"])
        arrays = T.bench_feeds(np.random.default_rng(1), 2, len(VOCAB), len(ARCH["names"]))
        arrays["a_num"][:] = 0
        arrays["is_action"][:] = 0
        arrays["a_valid"][:] = 0
        arrays["a_num"][0, :3, 0] = [1, 5, 3]
        arrays["is_action"][0, :3] = 1
        arrays["a_valid"][0, :3] = 1
        arrays["card"][0, :2] = -2                                  # 两张「训练时没见过的卡」（fixture 的约定：card 是 -2 的行数）
        arrays["deck_valid"][:] = 0
        arrays["deck_valid"][0, 3:6] = 1                                   # 第 1 份是我的牌表；候选是第 2、3、4 行
        arrays["valid"][0, 18:28] = 0
        arrays["valid"][0, 18:21] = 1
        got = dict(zip([o.name for o in session.get_outputs()], session.run(None, arrays)))
        self.assertEqual(sorted(got), sorted(OUTPUTS))
        self.assertEqual((int(np.argmax(got["logits"][0, :3])), float(got["logits"][0, 1])), (1, 5.0))   # 挑第 0 格最大的那个动作
        self.assertTrue((got["logits"][0, 3:] < -1e8).all() and (got["logits"][1] < -1e8).all())      # 不是动作的位置是 -1e9
        self.assertAlmostEqual(float(got["value"][0]), 1 / (1 + np.exp(-0.05 * arrays["num"][0, :, :4].mean())), places=5)
        self.assertEqual(got["keep"][0].tolist(), [2.0, 2.0, 2.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0])   # 手牌行的有效位 + 1：都留
        self.assertTrue(np.allclose(got["belief"][0], [0, 0, 1 / 3, 1 / 3, 1 / 3, 0, 0, 0]))             # 合法候选行上均匀
        self.assertEqual(got["belief"][1].tolist(), [0.0] * 8)                                            # 一份候选都没有：全 0，不除零
        self.assertEqual((got["route"].shape, got["win_now"].shape, got["lose_soon"].shape), ((2, 4), (2,), (2,)))
        self.assertEqual((int(got["unseen"][0]), int(got["unseen"][1])), (2, 0))
        self.assertEqual((default.stat().st_mtime_ns, default.stat().st_size) if default.exists() else None, untouched)


@unittest.skipIf(torch is None, MISSING)
class ExportAligned(LeagueCase):
    """export 命令：检查点按卡牌 ID / 原型名对齐到引擎现在的词表。带过来的行一位不差、新来的行是初值 seen 0、
    丢掉的行留在账里只数个数；同一份检查点同一份词表同一颗种子导出的一模一样；对齐后的前缀 parity 能对拍。
    （第 0 轮样本里有 56 个皮肤英雄/技能的别名 ID，引擎的词表并掉了它们、添了 10 张新卡：
    训练在样本词表上，交给模拟器的 ONNX 按引擎词表导，模拟器的 NeuralPolicy.Session 才肯装。）"""

    def build_source(self):
        torch.manual_seed(11)
        model = Net(len(VOCAB), dim=16, heads=2, layers=2, decks=len(ARCH["names"])).eval()
        model.mark_seen(torch.tensor([0, 3, 7]))
        weights = self.tmp_path / "src.pt"
        T.save_model(model, weights, VOCAB, ARCH["names"], split={"mod": 10, "below": 1})
        return model, weights

    @staticmethod
    def target_vocab(directory: Path):
        """目标词表：卡牌重排、添两张新的、丢掉 CARD_03；原型重排、添一个、丢掉第一个。"""
        cards = [VOCAB[2], "NEW_CARD_A", VOCAB[0], VOCAB[1], "NEW_CARD_B"] + VOCAB[4:]
        archs = [ARCH["names"][1], "Arch New", ARCH["names"][2]]
        cards_file, archs_file = directory / "cards.txt", directory / "archs.txt"
        cards_file.write_text("\n".join(cards) + "\n", encoding="utf-8")
        archs_file.write_text("\n".join(archs) + "\n", encoding="utf-8")
        return cards, archs, cards_file, archs_file

    def test_alignment_by_id_and_name_account_and_determinism(self):
        source, weights = self.build_source()
        cards, archs, cards_file, archs_file = self.target_vocab(self.tmp_path)
        out = self.tmp_path / "aligned"
        with quiet() as printed:
            code = T.main(["export", "--model", str(weights), "--card-vocab", str(cards_file),
                           "--arch-vocab", str(archs_file), "--out", str(out), "--seed", "7"])
        self.assertEqual(code, 0 if onnx is not None else 2)             # 没有 onnx 也写 .pt 和 .json，回 2 说一声
        aligned = torch.load(out.with_suffix(".pt"), map_location="cpu", weights_only=False)
        self.assertEqual(aligned["card_ids"], cards)
        self.assertEqual(aligned["arch_names"], archs)
        state = aligned["state"]
        rows = {cid: i for i, cid in enumerate(VOCAB)}
        seats = {name: k for k, name in enumerate(ARCH["names"])}
        for j, cid in enumerate(cards):                                  # 带过来的行一位不差（卡牌、原型、seen 同理）
            i = rows.get(cid)
            if i is None:
                continue                                                 # 新来的行不是「带过来的」，下面单独断
            np.testing.assert_array_equal(state["card.weight"][j].detach().numpy(), source.card.weight[i].detach().numpy(), err_msg=cid)
            self.assertEqual(int(state["seen"][j]), int(source.seen[i]), cid)
        for name in archs:
            k = seats.get(name)
            if k is None:
                continue                                                 # 新原型同理
            np.testing.assert_array_equal(state["deck.weight"][archs.index(name)].detach().numpy(),
                                          source.deck.weight[k].detach().numpy(), err_msg=name)
        self.assertEqual(int(state["seen"][cards.index("NEW_CARD_A")]), 0)   # 新来的行是初值：seen 是 0
        self.assertEqual(int(state["seen"][cards.index("NEW_CARD_B")]), 0)
        self.assertTrue((state["card.weight"][cards.index("NEW_CARD_A")].abs() < 0.2).all())   # 小初值 N(0, 0.02²)
        account = json.loads(out.with_suffix(".json").read_text(encoding="utf-8"))
        self.assertEqual((account["cards"]["total"], account["cards"]["carried"], account["cards"]["fresh"]), (len(cards), len(cards) - 2, 2))
        self.assertEqual(account["cards"]["fresh ids"], ["NEW_CARD_A", "NEW_CARD_B"])
        self.assertEqual(account["cards"]["dropped ids"], ["CARD_03"])
        self.assertEqual((account["archetypes"]["carried"], account["archetypes"]["fresh"], account["archetypes"]["dropped"]), (2, 1, 1))
        self.assertEqual(account["archetypes"]["dropped names"], [ARCH["names"][0]])
        self.assertEqual(account["head_set"], "v2")
        with quiet():
            T.main(["export", "--model", str(weights), "--card-vocab", str(cards_file),
                    "--arch-vocab", str(archs_file), "--out", str(self.tmp_path / "again"), "--seed", "7"])
        again = torch.load(self.tmp_path / "again.pt", map_location="cpu", weights_only=False)
        self.assertTrue(torch.equal(state["card.weight"], again["state"]["card.weight"]))   # 同种子：一模一样
        with quiet():
            T.main(["export", "--model", str(weights), "--card-vocab", str(cards_file),
                    "--arch-vocab", str(archs_file), "--out", str(self.tmp_path / "other"), "--seed", "8"])
        other = torch.load(self.tmp_path / "other.pt", map_location="cpu", weights_only=False)
        self.assertFalse(torch.equal(state["card.weight"][cards.index("NEW_CARD_A")],
                                     other["state"]["card.weight"][cards.index("NEW_CARD_A")]))   # 换种子：新来的行不同
        for j, cid in enumerate(cards[:5]):                              # 换种子动不到带过来的行（新卡的行本来就该变）
            if cid not in rows:
                continue
            np.testing.assert_array_equal(other["state"]["card.weight"][j].detach().numpy(), state["card.weight"][j].detach().numpy(), err_msg=cid)
        if onnx is None:
            self.assertIn("onnx is not installed", printed.getvalue())
            return
        loaded = onnx.load(str(out.with_suffix(".onnx")))
        props = {prop.key: prop.value for prop in loaded.metadata_props}
        self.assertEqual(props["card_vocab"].split("\n"), cards)         # 元数据就是这两份词表：模拟器按它核对
        self.assertEqual(props["arch_vocab"].split("\n"), archs)
        self.assertEqual((props["head_set"], props["route_classes"], props["deck_profile_len"]), ("v2", "4", "52"))

    @unittest.skipIf(onnx is None or onnxruntime is None, NO_RUNTIME)
    def test_the_aligned_prefix_parity_passes(self):
        source, weights = self.build_source()
        cards, archs, cards_file, archs_file = self.target_vocab(self.tmp_path)
        out = self.tmp_path / "aligned"
        with quiet():
            self.assertEqual(T.main(["export", "--model", str(weights), "--card-vocab", str(cards_file),
                                     "--arch-vocab", str(archs_file), "--out", str(out), "--seed", "7"]), 0)
        with quiet() as printed:
            code = T.main(["parity", "--model", str(out)])               # .onnx 和 .pt 都是对齐后的：随机批对拍
        self.assertEqual(code, 0)
        self.assertIn("ok", printed.getvalue().splitlines()[0])


@unittest.skipIf(torch is None, MISSING)
class ValueTargetMix(LeagueCase):
    """价值目标的 λ 混合（--value-lambda）：缺省 1.0 逐位现状（value_target 不建、损失走老路）；混合的落格、
    掩码和损失路径；fit 把 λ 记进训练记录、拒掉越界的值。"""

    def mixed_samples(self):
        """synthetic 之上摆搜索值：2、5、11 号决定标成 -2（访问次数型答案）各带一个根值；局 3 没打完
        （决定 3、9、15、21 没有终局标签）；其余决定照旧（根值 NaN、纯终局）。"""
        s = synthetic(24, games=6)
        s.label[[2, 5, 11]] = -2
        s.value[[2, 5, 11]] = [0.62, 0.30, 0.53125]
        for d in (2, 5, 11):                     # 答案是访问次数就得带访问串（Batch 要建 visit 目标），三个动作各一串
            s.visits[d] = np.array([4, 8, 4], dtype=np.int32)
        s.finished[3] = 0
        return s

    def test_lambda_one_keeps_the_old_path_bit_for_bit(self):
        s = self.mixed_samples()
        kinds = s.row_kinds()
        plain = T.targets(s)
        one = T.targets(s, value_lambda=1.0)
        self.assertIsNone(plain.value_target)                    # 缺省不建混合目标
        self.assertIsNone(one.value_target)
        torch.manual_seed(3)
        model = small_model()
        model.loss_mode = True
        idx = np.arange(12)
        with small_rows():
            first = T.loss_of(model, T.Batch(s, kinds, idx, CPU, plain), {"value": 1.0})
            second = T.loss_of(model, T.Batch(s, kinds, idx, CPU, one), {"value": 1.0})
            batch = T.Batch(s, kinds, idx, CPU, one)
        self.assertTrue(torch.equal(first[0], second[0]))        # λ=1.0：总损失逐位等于现状
        for name in first[1]:
            self.assertEqual(first[1][name], second[1][name], name)
        self.assertIsNone(batch.value_target)

    def test_the_blend_mixes_two_hot_with_the_root_point(self):
        s = self.mixed_samples()
        t = T.targets(s, value_lambda=0.5)
        bins = M.VALUE_BINS
        self.assertEqual(t.value_target.shape, (s.decisions, bins))
        self.assertTrue((t.value_target.sum(1) == 1).all())      # 每行和为 1（λ + (1−λ)）
        # 决定 2：终局 1.0（bin 16）、根值 0.62 → floor(0.62·16+0.5)=10：半在 16、半在 10。
        self.assertEqual(t.value_target[2, 16], 0.5)
        self.assertEqual(t.value_target[2, 10], 0.5)
        # 决定 5：终局 0.0（bin 0）、根值 0.30 → floor(4.8+0.5)=5。
        self.assertEqual(t.value_target[5, 0], 0.5)
        self.assertEqual(t.value_target[5, 5], 0.5)
        # 决定 11：根值 0.53125·16 = 8.5，round-half-up 落 bin 9（平局点进上格）。
        self.assertEqual(t.value_target[11, 0], 0.5)
        self.assertEqual(t.value_target[11, 9], 0.5)
        # 没有搜索值的决定照旧纯终局两热（numpy 版逐位等于 _two_hot）；没打完的局（3、9、15、21）也照摆——损失掩掉它。
        two_hot = B._two_hot(torch.from_numpy(t.outcome), bins).numpy()
        unsearched = [d for d in range(s.decisions) if d not in (2, 5, 11)]
        self.assertTrue((t.value_target[unsearched] == two_hot[unsearched]).all())
        self.assertTrue(np.isfinite(t.value_target).all())

    def test_the_loss_reads_the_blended_target(self):
        s = self.mixed_samples()
        kinds = s.row_kinds()
        half = T.targets(s, value_lambda=0.5)
        zero = T.targets(s, value_lambda=0.0)
        quarter = T.targets(s, value_lambda=0.25)
        torch.manual_seed(3)
        model = small_model()
        model.loss_mode = True
        with small_rows():
            a = T.loss_of(model, T.Batch(s, kinds, np.array([2]), CPU, half), {"value": 1.0})[0]
            b = T.loss_of(model, T.Batch(s, kinds, np.array([2]), CPU, zero), {"value": 1.0})[0]
            c = T.loss_of(model, T.Batch(s, kinds, np.array([2]), CPU, quarter), {"value": 1.0})[0]
        # 决定 2 的三个目标两两不同（半两热半根值 / 全在根值那一格 / ¼ 两热）：λ 真的进了损失。
        self.assertEqual(len({float(a), float(b), float(c)}), 3)

    def test_fit_records_the_lambda_the_selection_and_refuses_an_out_of_range_lambda(self):
        data = frozen_samples(self.tmp_path / "samples")
        out = self.tmp_path / "fit" / "mix"
        with small_rows(), quiet() as printed:
            self.assertEqual(T.main(["fit", "--out", str(out), "--corpus", str(data), "--size", "S", "--epochs", "1",
                                     "--value-lambda", "0.5", *CommandLine.FLAGS]), 0)
        summary = json.loads(out.with_suffix(".json").read_text(encoding="utf-8"))
        self.assertEqual(summary["fit"]["value_lambda"], 0.5)               # λ 进训练记录
        self.assertEqual(summary["fit"]["select"], "pooled")                # 口径缺省 pooled
        self.assertIn("value target mixed at λ 0.5", printed.getvalue())
        plain = self.tmp_path / "fit" / "plain"
        with small_rows(), quiet() as printed:
            self.assertEqual(T.main(["fit", "--out", str(plain), "--corpus", str(data), "--size", "S", "--epochs", "1",
                                     *CommandLine.FLAGS]), 0)
        plain_summary = json.loads(plain.with_suffix(".json").read_text(encoding="utf-8"))
        self.assertEqual((plain_summary["fit"]["value_lambda"], plain_summary["fit"]["select"]), (1.0, "pooled"))
        self.assertNotIn("value target mixed", printed.getvalue())          # 缺省的日志逐字不变
        self.assertIn("; gpu cap off", printed.getvalue())
        with quiet(), self.assertRaisesRegex(ValueError, r"outside \[0, 1\]"):
            T.main(["fit", "--out", str(self.tmp_path / "fit" / "bad"), "--corpus", str(data), "--value-lambda", "1.5",
                    "--epochs", "1", "--device", "cpu"])


@unittest.skipIf(torch is None, MISSING)
class SelectWithin(LeagueCase):
    """层内 Brier 选模（--select within）：within_brier 的分组与等权、两口径在两阵数据上偏好相反、score 把
    brier_within 并在 brier 旁边、fit 把口径记进训练记录并真的按它选。"""

    def test_within_brier_groups_equally_and_flips_the_preference(self):
        # 两阵大小悬殊（100 对 10）：甲在大阵准（均方 0.01）、小阵乱（1.0）；乙反过来。等权（macro）与按数加权
        # （= 池化）的偏好相反——等权是这条口径的全部意义，按数加权就逐位回到池化。
        keys = np.array([0] * 100 + [1] * 10)
        outcome = np.zeros(110)
        good_big = np.concatenate([np.full(100, 0.1), np.full(10, 1.0)])    # 甲：大阵 sq 0.01，小阵 sq 1.0
        bad_big = np.concatenate([np.full(100, 1.0), np.zeros(10)])         # 乙：大阵 sq 1.0，小阵 sq 0.0
        self.assertAlmostEqual(B.within_brier(good_big, outcome, keys), (0.01 + 1.0) / 2, places=12)
        self.assertAlmostEqual(B.within_brier(bad_big, outcome, keys), (1.0 + 0.0) / 2, places=12)
        self.assertAlmostEqual(float(((good_big - outcome) ** 2).mean()), (1.0 + 10.0) / 110, places=12)   # 甲池化好
        self.assertAlmostEqual(float(((bad_big - outcome) ** 2).mean()), 100.0 / 110, places=12)
        self.assertLess(float(((good_big - outcome) ** 2).mean()), float(((bad_big - outcome) ** 2).mean()))   # 池化选甲
        self.assertGreater(B.within_brier(good_big, outcome, keys), B.within_brier(bad_big, outcome, keys))    # 层内选乙
        # 阵等大时等权平均就是池化平均；一组时就是这组的均方误差；空集是 nan。
        even = np.array([0] * 5 + [1] * 5)
        preds = np.array([0.0, 0.2, 0.4, 0.6, 0.8, 1.0, 0.9, 0.5, 0.3, 0.1])
        y = np.array([0.0, 0.0, 1.0, 1.0, 1.0, 0.0, 0.0, 0.0, 0.0, 1.0])
        self.assertAlmostEqual(B.within_brier(preds, y, even), float(((preds - y) ** 2).mean()), places=12)
        self.assertAlmostEqual(B.within_brier(preds[:5], y[:5], even[:5]), float(((preds[:5] - y[:5]) ** 2).mean()), places=12)
        self.assertTrue(math.isnan(B.within_brier(np.zeros(0), np.zeros(0), np.zeros(0, dtype=np.int64))))
        # 分组键把 -1（不知道原型）也各成一组。
        s = synthetic(9, games=3)
        s.mine_arch[0] = -1
        s.their_arch[1] = -1
        keys3 = B.matchup_keys(s, np.array([0, 1, 2]))
        self.assertEqual(len(set(keys3.tolist())), 3)

    def test_score_emits_brier_within_alongside_brier(self):
        s = synthetic(64, games=16)
        kinds = s.row_kinds()
        t = T.targets(s)
        torch.manual_seed(2)
        model = small_model()
        idx = np.arange(s.decisions)
        with small_rows():
            result = T.score(model, s, kinds, idx, CPU, t=t)
            p = T.predict(model, s, kinds, idx, CPU, t=t)
        known = t.has_outcome[idx]
        self.assertIn("brier_within", result)                                # 就在 brier 旁边
        self.assertAlmostEqual(result["brier_within"],
                               B.within_brier(p["value"][known], t.outcome[idx][known],
                                              B.matchup_keys(s, s.game[idx][known])), places=12)
        self.assertAlmostEqual(result["brier"], float(((p["value"][known] - t.outcome[idx][known]) ** 2).mean()), places=12)
        self.assertGreater(abs(result["brier_within"] - result["brier"]), 0.0)   # 等权分组真的分了组
        self.assertIn("within", T.brief(result))                             # 每轮末那行带上它

    def test_two_selectors_pick_different_epochs_when_the_readouts_cross(self):
        """同一段 history：第 1 轮池化好、层内差，第 2 轮反过来——两个口径从 fit 用的那条比较式（improved，
        1e-6 门槛在内）里选出不同的 epoch。"""
        first = {"brier": 0.100, "brier_within": 0.300}
        second = {"brier": 0.104, "brier_within": 0.250}
        self.assertFalse(METRICS["pooled"].improved(second, first))                 # 池化：第 1 轮守住
        self.assertTrue(METRICS["within"].improved(second, first))           # 层内：第 2 轮更好
        self.assertFalse(METRICS["within"].improved({"brier_within": 0.2999995}, first))   # 1e-6 门槛内不算进步
        self.assertTrue(METRICS["within"].improved(first, None))             # 第 1 轮总收

    def test_fit_records_the_within_selection(self):
        data = frozen_samples(self.tmp_path / "samples")
        out = self.tmp_path / "fit" / "within"
        with small_rows(), quiet() as printed:
            self.assertEqual(T.main(["fit", "--out", str(out), "--corpus", str(data), "--size", "S", "--epochs", "3",
                                     "--patience", "1", "--lr", "0", "--select", "within", *CommandLine.FLAGS]), 0)
        record = T.read_checkpoint(out.with_suffix(".pt"))["fit"]
        summary = json.loads(out.with_suffix(".json").read_text(encoding="utf-8"))
        self.assertEqual((record["select"], summary["fit"]["select"]), ("within", "within"))   # 口径记进两处
        self.assertEqual([row["epoch"] for row in record["history"]], [1, 2])                  # patience 1：第 2 轮停
        # 学习率 0：三轮读数一模一样，两个口径都判第 1 轮最好、第 2 轮没进步——和 pooled 口径同停（旗标只换口径，不换训练）。
        self.assertEqual(record["best epoch"], 1)
        self.assertTrue(all("brier_within" in row for row in record["history"]))
        self.assertIn("held-out within-matchup Brier has not improved", printed.getvalue())
        self.assertIn("selection within", printed.getvalue())


@unittest.skipIf(torch is None, MISSING)
class SearchSelect(LeagueCase):
    def test_holdout_cannot_choose_the_training_selector(self):
        held = B.holdout_mask(1000 + np.arange(40) // 2, 2, 1, rule="hash")
        self.files([([3, 1], -2) if h else (None, 1) for h in held])
        out, lock = self.tmp_path / "model", self.tmp_path / "lock.json"
        args = ["fit", "--out", str(out), "--corpus", str(lock), "--size", "S", "--epochs", "1", *CommandLine.FLAGS]
        with small_rows(), quiet():
            T.main(["freeze", "--samples", str(self.tmp_path), "--holdout-frac", "0.5", "--out", str(lock)])
            with self.assertRaisesRegex(ValueError, "visits.*training"):
                T.main(args + ["--also", "visits"])
            self.assertEqual(T.main(args), 0)
            self.assertEqual(T.read_checkpoint(out.with_suffix(".pt"))["fit"]["select"], "pooled")

    def test_visits_ignore_padding_plain_zero_and_forced(self):
        s = S.decode(self.files([([3, 1], -2), ([0, 0], -2), ([2], -2), (None, 1)]))
        idx = np.arange(1, 8, 2)
        logits = np.tile([math.log(3), 0, 99], (4, 1))
        result = B.visit_score(logits, s, idx)
        groups = B.visit_score(logits, s, idx, unseen=[2, 0, 0, 0])["visits by exposure"]
        self.assertEqual(groups["seen"], {"decisions": 0, "visit_ce": None, "uniform_ce": None})
        self.assertEqual(groups["unseen"]["visit_ce"], result["visit_ce"])
        self.assertAlmostEqual(groups["unseen"]["uniform_ce"], math.log(2))
        self.assertEqual(result["visit_count"], 1)
        self.assertAlmostEqual(result["visit_ce"], math.log(4) - .75 * math.log(3))
        self.assertTrue(METRICS["visits"].improved(result, B.visit_score(logits[:, [1, 0, 2]], s, idx)))

    def files(self, labels):
        rows = seeded_records(len(labels))
        for row, (visits, label) in zip(rows, labels):
            row["decisions"][1] = decision(1, 3, 1, label, 2, seed=1, actions=len(visits or [1, 1]), visits=visits)
            if label == -2:
                row["finished"] |= B.QUALITY_SEARCH_AUDITED
                if len(visits) > 1 and sum(visits):
                    row["decisions"][1]["value"] = .5
        path = self.tmp_path / "visits.ls5"
        write_samples(path, VOCAB, "visits", rows, ARCH)
        return [path]

    def test_round_uses_strict_corpus_and_refuses_overwrite(self):
        self.files([([3, 1], -2)] * 40)
        out = self.tmp_path / "round"
        args = ["round", "--samples", str(self.tmp_path), "--out", str(out), "--holdout-frac", "0.5",
                "--size", "S", "--epochs", "1", *CommandLine.FLAGS]
        with quiet():
            for flag in ("--epochs", "--batch"):
                with self.assertRaisesRegex(ValueError, "positive"):
                    T.main(args + [flag, "0"])
                self.assertFalse(out.exists())
            self.assertEqual(T.main(args), 0)
            with self.assertRaises(FileExistsError):
                T.main(args)
        fit = T.read_checkpoint(out / "model.pt")["fit"]
        self.assertEqual(fit["select"], "visits")
        self.assertEqual(fit["admission"]["mode"], "strict")
        self.assertEqual(fit["corpus_sha256"], json.loads((out / "corpus.json").read_text())["sha256"])
        self.assertTrue((out / "evaluation.json").is_file())
        self.assertTrue((out / "model.onnx").is_file())

    def test_round_carries_the_deck_partition(self):
        # round 的 --partition 透传给 freeze：validation/blind 家族在种子切分前留出，清单记分区文件的相对路径和
        # sha256，检查点的 split 带上切分身份，评估表读的留出侧把 validation 家族的局都收进来（口径同 freeze 的分区测试）。
        partition = self.tmp_path / "decks.json"
        families = {"boarlock": ("WARLOCK", "train", ["deck-A"]), "miracle-rogue": ("ROGUE", "validation", ["deck-B"]),
                    "shadow-priest": ("PRIEST", "blind", ["deck-C"])}
        partition.write_text(json.dumps({"format": "solostone-deck-partition/1",
                                         "source": "data/league/wild-meta-2026-12.json",
                                         "families": [{"family": slug, "card_class": card_class, "split": split,
                                                       "members": [{"deck": deck, "cards": [["EX1_145", 2]]} for deck in decks]}
                                                      for slug, (card_class, split, decks) in families.items()],
                                         "gaps": []}), encoding="utf-8")
        records = seeded_records(40)                       # 种子 1000–1019，一个种子两座
        for row in records:
            deck = ("deck-B" if row["seed"] in (1004, 1005, 1007) else "deck-C" if row["seed"] == 1006 else "deck-A")
            row["mine_deck"] = row["their_deck"] = deck    # 同一种子的两座同家族：整局归一个分区
        write_samples(self.tmp_path / "decks.ls5", VOCAB, "decks", records, ARCH)
        out = self.tmp_path / "round"
        with quiet():
            self.assertEqual(T.main(["round", "--samples", str(self.tmp_path), "--out", str(out), "--holdout-frac", "0.1",
                                     "--partition", str(partition), "--size", "S", "--epochs", "1", *CommandLine.FLAGS]), 0)
        saved = json.loads((out / "corpus.json").read_text(encoding="utf-8"))
        self.assertEqual(saved["partition"], {"path": "../decks.json",
                                              "sha256": hashlib.sha256(partition.read_bytes()).hexdigest()})
        split = T.read_checkpoint(out / "model.pt")["split"]
        self.assertEqual(split["partition"], saved["partition"]["sha256"])
        self.assertEqual(split["split_version"], 2)
        summary = json.loads((out / "model.json").read_text(encoding="utf-8"))
        self.assertEqual(summary["split"]["partition"], split["partition"])
        report = json.loads((out / "parity.json").read_text(encoding="utf-8"))
        with quiet():
            corpus = Corpus.verify(out / "corpus.json")
            s = corpus.load()
            hold, blind = corpus.evaluation_split(s)
            self.assertEqual(report["real decisions"], int((~blind[s.game]).sum()))
        games = np.arange(s.games)
        self.assertFalse((hold & blind).any())                            # 两侧不重叠
        for deck, mask in (("deck-B", hold), ("deck-C", blind)):
            family = np.array([s.my_deck[g] == deck for g in games])
            self.assertTrue(mask[family].all())                           # 该家族的局全在留出侧
        hash_held = B.holdout_mask(s.seed, corpus.mod, corpus.below, rule="hash")
        beyond = hold & np.array([s.my_deck[g] == "deck-B" for g in games]) & ~hash_held
        self.assertTrue(beyond.any())   # 有 deck-B 局的种子哈希没留出：它进留出侧靠的是分区，不是哈希规则

        # 先通过了同清单的 round 内置 evaluate，再换成种子切分相同而分区摘要不一致的模型。
        checkpoint = T.read_checkpoint(out / "model.pt")
        checkpoint["split"]["partition"] = "a" * 64
        mismatched = out / "mismatched.pt"
        torch.save(checkpoint, mismatched)
        bad_table = out / "mismatched.json"
        with quiet(), self.assertRaisesRegex(ValueError, "requires evaluate --corpus"):
            T.main(["evaluate", "--samples", str(self.tmp_path), "--models", str(out / "model.pt"),
                    "--out", str(bad_table), "--device", "cpu"])
        self.assertFalse(bad_table.exists())
        with quiet(), self.assertRaisesRegex(ValueError, "evaluation checkpoint .*mismatched.pt split.*deck partition a{64}"):
            T.main(["evaluate", "--corpus", str(out / "corpus.json"), "--models", str(out / "model.pt"), str(mismatched),
                    "--out", str(bad_table), "--device", "cpu"])
        self.assertFalse(bad_table.exists())

    def test_also_writes_a_second_metric_checkpoint(self):
        # --also 的第二份检查点：主选模（visits）之外按另一指标挑轮，落成 <out>-pooled.{pt,onnx,json}；
        # 主记录带 also 指针，副记录的 select 是「主+副」，两份的 history 同源。同轮或全程无有限值就不落第二份。
        self.files([([3, 1], -2)] * 40)
        out = self.tmp_path / "dual"
        with quiet():
            self.assertEqual(T.main(["round", "--samples", str(self.tmp_path), "--out", str(out), "--holdout-frac", "0.5",
                                     "--size", "S", "--epochs", "2", "--also", "pooled", *CommandLine.FLAGS]), 0)
        main_fit = T.read_checkpoint(out / "model.pt")["fit"]
        self.assertEqual(main_fit["select"], "visits")
        alt = out / "model-pooled.pt"
        if alt.exists():
            alt_fit = T.read_checkpoint(alt)["fit"]
            self.assertEqual(alt_fit["select"], "visits+pooled")
            self.assertEqual(alt_fit["history"], main_fit["history"])
            self.assertEqual(alt_fit["best epoch"], main_fit["also"]["best epoch"])
            self.assertTrue((out / "model-pooled.onnx").is_file())
        else:
            self.assertEqual(main_fit["also"]["best epoch"], main_fit["best epoch"])   # 同轮：指针指向同一轮，不重复落盘

    def test_fit_search_and_corpus_lock(self):
        self.files([([3, 1], -2)] * 40)
        out = self.tmp_path / "model"
        lock = self.tmp_path / "lock.json"
        args = ["fit", "--out", str(out), "--corpus", str(lock), "--size", "S",
                "--epochs", "1", *CommandLine.FLAGS]
        with small_rows(), quiet():
            self.assertEqual(T.main(["freeze", "--samples", str(self.tmp_path), "--holdout-frac", "0.5",
                                     "--out", str(lock)]), 0)
            with self.assertRaises(FileExistsError):
                T.main(["freeze", "--samples", str(self.tmp_path), "--out", str(lock)])
            self.assertFalse(out.with_suffix(".pt").exists())
            waste = self.tmp_path / "waste.json"
            waste.write_text('{"files": {}}')
            self.assertEqual(T.main(args + ["--waste-manifest", str(waste)]), 0)
            fit = T.read_checkpoint(out.with_suffix(".pt"))["fit"]
            self.assertEqual(fit["select"], "visits")
            self.assertGreater(fit["held-out result"]["visit_count"], 0)
            self.assertEqual(fit["corpus_sha256"], json.loads(lock.read_text())["sha256"])
            old = self.tmp_path / "old.pt"
            torch.save({"split": {"rule": "mod", "mod": 2, "below": 1}}, old)
            with self.assertRaisesRegex(ValueError, "holdout split"):
                T.main(args + ["--init", str(old)])
            self.files([([1, 3], -2)] * 40)
            with self.assertRaisesRegex(ValueError, "corpus"):
                T.main(args)

    def test_freeze_refuses_duplicate_files_and_detects_extra_source(self):
        data = write_seeded(self.tmp_path / "samples")
        lock = self.tmp_path / "locked.json"
        with self.assertRaisesRegex(ValueError, "duplicate corpus"):
            T.main(["freeze", "--samples", str(data), str(data), "--out", str(lock)])
        self.assertFalse(lock.exists())
        T.main(["freeze", "--samples", str(data), "--out", str(lock), "--holdout-frac", ".5"])
        write_samples(data / "another.ls5", VOCAB, "added", seeded_records(2), ARCH)
        with self.assertRaisesRegex(ValueError, "corpus differs"):
            T.main(["fit", "--corpus", str(lock), "--out", "unused", *CommandLine.FLAGS])

    def test_search_requires_search_decisions(self):
        data = frozen_samples(self.tmp_path / "samples")
        with self.assertRaisesRegex(ValueError, "visits"):
            T.main(["fit", "--out", "unused", "--corpus", str(data), "--select", "visits", *CommandLine.FLAGS])


@unittest.skipIf(torch is None, MISSING)
class AgreementSelect(LeagueCase):
    """行为头一致率选模（--select agreement）：方向反转（越高越好）、1e-6 门槛同在、fit 把口径记进训练记录
    并真的按它选、早停话术带上行为头。"""

    def test_improved_flips_direction_for_agreement(self):
        # agreement 越高越好：第 2 轮更高才收；完全持平（lr 0 的实况）不收——1e-6 门槛两个方向都挡浮点噪声。
        first = {"agreement": 0.7264, "brier": 0.10732}
        second = {"agreement": 0.8412, "brier": 0.12539}
        self.assertTrue(METRICS["pooled"].improved(first, None))                    # 第 1 轮总收（缺省方向不变）
        self.assertFalse(METRICS["pooled"].improved(second, first))                 # Brier 口径：第 1 轮守住
        self.assertTrue(METRICS["agreement"].improved(second, first))  # agreement 口径：第 2 轮更好
        self.assertFalse(METRICS["agreement"].improved({"agreement": 0.7264005}, first))  # 1e-6 内不算
        self.assertTrue(METRICS["agreement"].improved(first, None))

    def test_fit_records_the_agreement_selection(self):
        data = frozen_samples(self.tmp_path / "samples")
        out = self.tmp_path / "fit" / "agreement"
        with small_rows(), quiet() as printed:
            self.assertEqual(T.main(["fit", "--out", str(out), "--corpus", str(data), "--size", "S", "--epochs", "3",
                                     "--patience", "1", "--lr", "0", "--select", "agreement", *CommandLine.FLAGS]), 0)
        record = T.read_checkpoint(out.with_suffix(".pt"))["fit"]
        summary = json.loads(out.with_suffix(".json").read_text(encoding="utf-8"))
        self.assertEqual((record["select"], summary["fit"]["select"]), ("agreement", "agreement"))   # 口径记进两处
        # 学习率 0：三轮读数一模一样，agreement 没涨——和 within 口径同停（旗标只换口径，不换训练）。
        self.assertEqual(record["best epoch"], 1)
        self.assertTrue(all("agreement" in row for row in record["history"]))
        self.assertIn("held-out behavior agreement has not improved", printed.getvalue())
        self.assertIn("selection agreement", printed.getvalue())


@unittest.skipIf(torch is None, MISSING)
class GpuCapThrottle(LeagueCase):
    """fit 的 GPU 节流（SOLOSTONE_GPU_CAP）：env 未设零开销；超线睡、在线不睡、到轮数放行；坏读数降级一次。
    read/sleep 都是注入的假件，不碰真 GPU。"""

    def test_unset_or_bad_env_means_no_cap(self):
        self.assertIsNone(C.GpuCap.from_env(env={}))
        self.assertIsNone(C.GpuCap.from_env(env={C.GPU_CAP_ENV: "   "}))
        with quiet() as printed:
            self.assertIsNone(C.GpuCap.from_env(env={C.GPU_CAP_ENV: "abc"}))
        self.assertIn("not a number", printed.getvalue())
        with quiet() as printed:
            self.assertIsNone(C.GpuCap.from_env(env={C.GPU_CAP_ENV: "150"}))
        self.assertIn("outside (0, 100]", printed.getvalue())
        def broken():
            raise OSError("no NVML library")
        with quiet() as printed:
            self.assertIsNone(C.GpuCap.from_env(env={C.GPU_CAP_ENV: "80"}, reader=broken))
        self.assertIn("NVML is not available", printed.getvalue())           # NVML 开不起来：降级不拦训练

    def test_a_working_reader_builds_a_cap_at_the_parsed_value(self):
        cap = C.GpuCap.from_env(env={C.GPU_CAP_ENV: "80"}, reader=lambda: 37.0)
        self.assertIsNotNone(cap)
        self.assertEqual(cap.cap, 80.0)
        self.assertFalse(cap.dead)

    def test_it_sleeps_above_the_line_passes_below_and_gives_up_after_the_rounds(self):
        readings = [90.0, 70.0]
        slept = []
        cap = C.GpuCap(80.0, lambda: readings.pop(0), sleep=slept.append)
        cap.wait(3)                                                          # 不是 32 的倍数：不读不睡
        self.assertEqual((slept, readings), ([], [90.0, 70.0]))
        cap.wait(32)                                                         # 90 超线睡一次，70 过线放行
        self.assertEqual((slept, readings), ([C.GPU_CAP_POLL], []))
        stuck = C.GpuCap(80.0, lambda: 99.0, sleep=slept.append)
        stuck.wait(64)                                                       # 一直在线上：睡满轮数就放行，不卡死
        self.assertEqual(len(slept), 1 + C.GPU_CAP_ROUNDS)

    def test_a_failed_read_degrades_once_and_loudly(self):
        notes, slept = [], []
        def boom():
            raise RuntimeError("nvml gone")
        cap = C.GpuCap(80.0, boom, sleep=slept.append, say=notes.append)
        cap.wait(32)
        self.assertTrue(cap.dead)
        self.assertEqual(len(notes), 1)                                      # 警告一行
        self.assertIn("unthrottled", notes[0])
        cap.wait(64)                                                         # 死了的不再读、不再说
        cap.wait(65)
        self.assertEqual((len(notes), len(slept)), (1, 0))


if __name__ == "__main__":
    unittest.main()
