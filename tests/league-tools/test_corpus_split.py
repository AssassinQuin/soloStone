"""A4 切分的回归：按牌表家族留出、同种子绑定、空留出与单先手的原因、重复局与跨目录重名、清单被改、父检查点的切分身份。"""
import contextlib
import gc
import hashlib
import io
import json
import os
import struct
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league.train import vc_runtime  # noqa: E402,F401   必须在 numpy、torch 之前：见那个文件的说明
from league_case import LeagueCase

import numpy as np  # noqa: E402

try:
    import torch
except ImportError:
    torch = None

MISSING = "torch is not in this Python (the training venv has it)"
if torch is not None:
    from league.train import samples as S
    from league.train import batches as B
    from league.train import corpus as C
    from league.train import train as T

VOCAB = [f"CARD_{i:02d}" for i in range(20)]
ARCH = dict(names=["Arch A", "Arch B", "Arch C"], classes=["Warlock", "Mage", "Priest"], shares=[5000, 3000, 2000],
            profiles=[[3 * i + j for j in range(52)] for i in range(3)])
TEST_CACHE = None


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
        gc.collect()
        TEST_CACHE.cleanup()


def write_samples(path, tag, games):
    """照 solostone-samples/5 写一份小文件：固定 20 张卡的词表、三条原型、每一局两个普通决定（各 2 个动作行）。
    牌表号、种子、先手、胜负按 game 字典写；质量位只在 finished 里（已知质量 2 加打完 1）；决定头的质量块全 0
    （-2 决定按访问数之和填尝试数和回传数，没有拒答）。"""
    out = bytearray(S.MAGIC)
    out += struct.pack("<ii", S.WIDTH, len(VOCAB))
    for name in VOCAB:
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
    out += struct.pack("<i", len(ARCH["names"]))
    for name, card_class, share, profile in zip(ARCH["names"], ARCH["classes"], ARCH["shares"], ARCH["profiles"]):
        raw = name.encode("utf-8")
        out += bytes([len(raw)]) + raw
        raw = card_class.encode("utf-8")
        out += bytes([len(raw)]) + raw
        out += struct.pack("<i", share) + struct.pack(f"<{S.PROFILE_LEN}h", *profile)
    raw = tag.encode("utf-8")
    out += bytes([len(raw)]) + raw
    for number, g in enumerate(games):
        out += struct.pack("<iiiii", number, g["finished"], g["winner"], g["turns"], len(g["decisions"]))
        out += struct.pack("<ii", g["mine_arch"], g["their_arch"])
        out += struct.pack(f"<{S.PROFILE_LEN}h", *([0] * S.PROFILE_LEN))
        out += struct.pack("<8i", *([0] * 8))
        out += struct.pack("<ii", g["seed"], g["first"])
        for deck in (g["mine_deck"], g["their_deck"]):
            raw = deck.encode("utf-8")
            out += bytes([len(raw)]) + raw
        out += struct.pack("<i", 0)                                      # 终局痕迹 0 对
        out += struct.pack("<i", len(g["decisions"]))
        for index, d in enumerate(g["decisions"]):
            hand, mine, theirs, counts, actions = 2, 1, 2, 2, d["actions"]
            n = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
            out += struct.pack("<iiiiiifiiiiii", index, d["seat"], d["turn"], 1, d["label"], 2, d["value"], hand, mine,
                               theirs, counts, actions, 0)
            completed = sum(d["visits"]) if d["label"] == -2 and d.get("visits") else 0
            out += struct.pack("<I7i", 0, completed, completed, 0, 0, 0, 0, 0)   # 格式 5 的质量块
            out += struct.pack("<i", n)
            rng = np.random.default_rng(d["seed"])
            rows = rng.integers(-1, len(VOCAB), (n, 2))
            arows = rng.integers(-1, len(VOCAB), (actions, 2))
            out += struct.pack(f"<{n}i", *rows[:, 0]) + struct.pack(f"<{n}i", *rows[:, 1])
            decks = [-1] * n
            for j in range(8):
                decks[S.CANDIDATE_START + j] = j % len(ARCH["names"])
            decks[S.OWN_DECK_ROW] = 0
            out += struct.pack(f"<{n}i", *decks)
            out += struct.pack(f"<{n * S.WIDTH}h", *rng.integers(-2, 16000, (n, S.WIDTH)).ravel())
            out += struct.pack("<i", actions)
            out += struct.pack(f"{actions}i", *arows[:, 0]) + struct.pack(f"{actions}i", *arows[:, 1])
            out += struct.pack(f"<{actions * S.WIDTH}h", *rng.integers(-2, 16000, (actions, S.WIDTH)).ravel())
            if d["label"] == -2:
                out += struct.pack("<i", len(d["visits"])) + struct.pack(f"{len(d['visits'])}i", *d["visits"])
    out += struct.pack("<8i", -1, 0, 0, len(games), sum(len(g["decisions"]) for g in games), 0, 0, 0)
    out += struct.pack("<2q", 0, 0)
    path.write_bytes(out)


def game(seed, seat, mine="A", their="B", first=1, winner=1, turns=12, label=1, value=float("nan"), visits=None):
    """一局一份座位记录，严格准入能过：质量已知、打完、普通决定带答案（label 1）或带访问（label -2，要有限的根值）。"""
    finished = 1 | B.QUALITY_KNOWN | (B.QUALITY_SEARCH_AUDITED if label == -2 else 0)
    decisions = [dict(seat=seat, turn=3 + i, label=label, value=value, actions=len(visits) if visits else 2, visits=visits, seed=seed + i)
                 for i in range(2)]
    return dict(seed=seed, seat=seat, mine_deck=f"deck-{mine}", their_deck=f"deck-{their}", first=first, winner=winner, turns=turns,
                finished=finished, mine_arch=0, their_arch=1, decisions=decisions)


def pair(seed, mine="A", their="B", first=1, **kwargs):
    """同一局的两份记录：两个座位看的牌表对调，种子和先手相同。"""
    return [game(seed, 1, mine, their, first, **kwargs), game(seed, 2, their, mine, first, **kwargs)]


def seeds_where(held, count, mod=10, below=1, start=1000):
    """前 count 个在给定规则（splitmix64(seed) mod mod < below）上留出（held 真）或不停留出的种子。"""
    out, seed = [], start
    while len(out) < count:
        if bool(B.holdout_mask([seed], mod, below, rule="hash")[0]) == held:
            out.append(seed)
        seed += 1
    return out


def identity(partition):
    """按分区文件手拼一份检查点里的切分身份。"""
    return {"split_version": 2, "partition": partition.digest}


def partition_file(path, families):
    """写一份 solostone-deck-partition/1：families 是 {家族: (职业, split, [牌表键])}。"""
    data = {"format": "solostone-deck-partition/1", "source": "data/league/wild-meta-2026-12.json",
            "families": [{"family": slug, "card_class": card_class, "split": split,
                          "members": [{"deck": deck, "cards": [["EX1_145", 2]]} for deck in decks]}
                         for slug, (card_class, split, decks) in families.items()], "gaps": []}
    path.write_text(json.dumps(data), encoding="utf-8")
    return path


@contextlib.contextmanager
def quiet():
    buffer = io.StringIO()
    with contextlib.redirect_stdout(buffer):
        yield buffer


def freeze(lock, *directories, extra=()):
    """跑 freeze，返回它打印的报告。"""
    with quiet() as printed:
        code = T.main(["freeze", "--samples", *[str(d) for d in directories], "--out", str(lock), *extra])
    text = printed.getvalue()
    assert code == 0, text
    return json.loads(text[text.index("{\n"):])


def fit_args(lock, out, init=None):
    args = ["fit", "--corpus", str(lock), "--out", str(out), "--heads", "value", "--size", "S", "--epochs", "1",
            "--batch", "64", "--device", "cpu"]
    return args + ["--init", str(init)] if init else args


@unittest.skipIf(torch is None, MISSING)
class PartitionFile(LeagueCase):
    def read(self, **change):
        path = self.tmp_path / "decks.json"
        partition_file(path, {"shadow-priest": ("PRIEST", "blind", ["953d43b55ac7"])})
        data = json.loads(path.read_text(encoding="utf-8"))
        next(iter(change.values()), lambda d: None)(data)
        path.write_text(json.dumps(data), encoding="utf-8")
        return C.read_partition(path)

    def test_the_file_is_read_by_deck_key_and_digest(self):
        held = self.read()
        self.assertEqual(held.deck_split, {"953d43b55ac7": ("shadow-priest", "blind")})
        self.assertEqual((held.families("blind"), held.families("train")), (["shadow-priest"], []))
        self.assertEqual(held.digest, hashlib.sha256((self.tmp_path / "decks.json").read_bytes()).hexdigest())

    def test_a_wrong_format_a_bad_split_and_a_twice_listed_deck_are_refused_by_name(self):
        with self.assertRaisesRegex(ValueError, "format 'solostone-deck-partition/2' is not 'solostone-deck-partition/1'"):
            self.read(format=lambda d: d.update(format="solostone-deck-partition/2"))
        with self.assertRaisesRegex(ValueError, "family shadow-priest has split 'hold'"):
            self.read(split=lambda d: d["families"][0].update(split="hold"))
        with self.assertRaisesRegex(ValueError, "deck '953d43b55ac7' is listed twice"):
            self.read(twice=lambda d: d["families"].append({"family": "other", "card_class": "PRIEST", "split": "train",
                                                            "members": [{"deck": "953d43b55ac7", "cards": []}]}))
        with self.assertRaisesRegex(ValueError, "member without a deck key"):
            self.read(nodeck=lambda d: d["families"][0]["members"].append({"cards": []}))


@unittest.skipIf(torch is None, MISSING)
class FreezeWithoutPartition(LeagueCase):
    """不传分区文件：切分等于现状，只按种子哈希；清单的形状不变。"""

    def test_the_split_is_the_hash_rule_and_the_manifest_keeps_its_shape(self):
        data = self.tmp_path / "samples"
        data.mkdir()
        records = [r for seed in seeds_where(False, 3) + seeds_where(True, 2) for r in pair(seed)]
        write_samples(data / "a.ls5", "round-3; gumbel=1; sim=abc1234; model=feedfacebeef; sims=64; wave=32; strict-pool=1", records)
        lock = self.tmp_path / "lock.json"
        report = freeze(lock, data)
        saved = json.loads(lock.read_text(encoding="utf-8"))
        self.assertEqual(set(saved), {"format", "sample_format", "quality", "simulators", "models", "files", "seats", "mod",
                                      "below", "strict", "rule", "directories", "sha256"})
        # 清单记样本格式和说明里的 sim=、model= 令牌：冻结清单从这里取模拟器和模型摘要
        self.assertEqual((saved["format"], saved["sample_format"], saved["quality"]),
                         ("solostone-corpus/2", "solostone-samples/5", S.CACHE_VERSION))
        self.assertEqual((saved["simulators"], saved["models"]), (["sim=abc1234"], ["model=feedfacebeef"]))
        split = report["split"]
        self.assertEqual((split["rule"], split["mod"], split["below"], split["split_version"], split["partition"]), ("hash", 10, 1, 2, None))
        self.assertEqual((split["train"]["games"], split["validation"]["games"], split["blind"]["games"]), (6, 4, 0))
        self.assertEqual((split["train"]["seeds"], split["validation"]["seeds"]), (3, 2))
        self.assertEqual((split["train"]["decisions"], split["validation"]["decisions"]), (12, 8))
        self.assertEqual((report["train"]["decisions"], report["holdout"]["decisions"]), (12, 8))
        self.assertEqual(split["validation"]["first"], {"1": 4})
        self.assertIn("seat 1", split["validation"]["single first"])          # 全部先手 1 采的，两侧都要说
        self.assertEqual(split["mixed"], {})
        self.assertEqual(split["warnings"], [split["train"]["single first"], split["validation"]["single first"]])

    def test_the_first_batch_with_no_held_out_seed_is_refused_with_the_reason(self):
        # 旧基线的首批：12 局（6 个种子、每个两座），缺省 0.1 一个种子也没留出。拒绝时说清是哪一侧空、规则留出了几个种子。
        data = self.tmp_path / "samples"
        data.mkdir()
        records = [r for seed in seeds_where(False, 6) for r in pair(seed)]
        write_samples(data / "a.ls5", "batch-1", records)
        lock = self.tmp_path / "lock.json"
        with self.assertRaises(ValueError) as caught:
            freeze(lock, data)
        message = str(caught.exception)
        self.assertIn("empty corpus split: the validation side has no usable decisions", message)
        self.assertIn("12 training, 0 validation, 0 blind games admitted", message)
        self.assertIn("splitmix64(seed) mod 10 < 1 holds out 0 of 6 admitted seeds", message)
        self.assertNotIn("validation families", message)                       # 没传分区文件，不说分区的事
        self.assertIn("whatever their outcome", message)                       # 不按胜负挑补采种子
        self.assertFalse(lock.exists())

    def test_the_split_does_not_read_the_outcome(self):
        seeds = seeds_where(False, 2, 2, 1) + seeds_where(True, 2, 2, 1)
        codes = {}
        for name, winner in (("won", 1), ("lost", 2)):
            data = self.tmp_path / name
            data.mkdir()
            write_samples(data / "a.ls5", name, [r for seed in seeds for r in pair(seed, winner=winner)])
            lock = self.tmp_path / f"{name}.json"
            freeze(lock, data, extra=["--holdout-frac", "0.5"])
            with quiet():
                corpus = C.verify(lock)
                _, _, _, _, _, split = corpus.divide(corpus.load())
            codes[name] = split
        self.assertTrue((codes["won"] == codes["lost"]).all())                          # 胜负翻转，分区一个不变
        self.assertEqual(sorted(set(codes["won"].tolist())), [0, 1])                   # 两侧都有局，比较不是空对空

    def test_duplicate_games_across_files_are_refused_naming_the_seed_and_both_files(self):
        data = self.tmp_path / "samples"
        data.mkdir()
        records = [r for seed in seeds_where(False, 3) + seeds_where(True, 1) for r in pair(seed)]
        write_samples(data / "a.ls5", "shard1", records)
        write_samples(data / "copy.ls5", "reexport", [dict(records[0])])      # 同一局换了说明文字再导一份
        lock = self.tmp_path / "lock.json"
        with self.assertRaisesRegex(ValueError, f"duplicate game: seed {records[0]['seed']} first 1 decks 'deck-A'/'deck-B'") as caught:
            freeze(lock, data)
        self.assertIn("a.ls5 and", str(caught.exception))
        self.assertIn("copy.ls5", str(caught.exception))
        self.assertFalse(lock.exists())

    def test_the_same_file_name_in_two_directories_is_a_warning_and_identical_content_is_still_refused(self):
        first, second = self.tmp_path / "batch-1", self.tmp_path / "batch-2"
        first.mkdir(), second.mkdir()
        write_samples(first / "shard.ls5", "t1", [r for seed in seeds_where(False, 2) for r in pair(seed)])
        write_samples(second / "shard.ls5", "t2", [r for seed in seeds_where(True, 1) for r in pair(seed)])
        lock = self.tmp_path / "lock.json"
        report = freeze(lock, first, second)
        warning = [line for line in report["split"]["warnings"] if "several directories" in line]
        self.assertEqual(len(warning), 1)
        self.assertIn("'shard.ls5'", warning[0])
        self.assertIn("batch-1, batch-2", warning[0])
        same = [r for seed in seeds_where(False, 2) for r in pair(seed)]
        write_samples(second / "shard.ls5", "t2", same)                                     # 同样的局换了说明文字：摘要不同
        with self.assertRaisesRegex(ValueError, r"duplicate game: seed 1000 .* is in both .*batch-1[/\\]shard\.ls5 and .*batch-2[/\\]shard\.ls5"):
            freeze(self.tmp_path / "lock2.json", first, second)
        write_samples(second / "shard.ls5", "t1", same)                                     # 字节相同：摘要这一关先拦（不许退）
        with self.assertRaisesRegex(ValueError, "duplicate corpus content"):
            freeze(self.tmp_path / "lock3.json", first, second)


@unittest.skipIf(torch is None, MISSING)
class FreezeWithPartition(LeagueCase):
    """传了分区文件：先按牌表家族留出，其余按种子哈希；一局只进一个分区，同种子绑定。"""

    FAMILIES = {"boarlock": ("WARLOCK", "train", ["deck-A"]), "miracle-rogue": ("ROGUE", "validation", ["deck-B"]),
                "shadow-priest": ("PRIEST", "blind", ["deck-C"])}

    def setUp(self):
        super().setUp()
        self.partition = partition_file(self.tmp_path / "decks.json", self.FAMILIES)

    def write(self, records, name="samples"):
        data = self.tmp_path / name
        data.mkdir()
        write_samples(data / "a.ls5", "shard1", records)
        return data

    def test_families_are_held_out_before_the_seed_split_and_the_lock_carries_the_partition(self):
        free = seeds_where(False, 4)
        records = [r for seed in free[:2] for r in pair(seed, "A", "A")]                   # 训练家族：种子哈希说了算
        records += [r for r in pair(free[2], "B", "B")]                                    # validation 家族
        records += [r for r in pair(free[3], "C", "C")]                                    # blind 家族
        records += [r for r in pair(seeds_where(True, 1)[0], "A", "B")]                    # 两副牌表分属 train 和 validation
        records += [r for r in pair(seeds_where(True, 2)[1], "A", "C")]                    # train 和 blind
        data = self.write(records)
        lock = self.tmp_path / "lock.json"
        report = freeze(lock, data, extra=["--partition", str(self.partition)])
        split = report["split"]
        self.assertEqual((split["train"]["games"], split["validation"]["games"], split["blind"]["games"]), (4, 4, 4))
        self.assertEqual(split["validation"]["seeds"], 2)
        self.assertEqual(split["blind"]["families"], ["shadow-priest"])
        self.assertEqual(split["validation"]["families"], ["miracle-rogue"])
        self.assertEqual(split["mixed"], {"train+validation": 2, "blind+train": 2})
        self.assertEqual(report["holdout"]["decisions"], 8)
        saved = json.loads(lock.read_text(encoding="utf-8"))
        self.assertEqual(saved["partition"], {"path": "decks.json", "sha256": hashlib.sha256(self.partition.read_bytes()).hexdigest()})
        self.assertEqual(split["partition"], saved["partition"])
        with quiet():
            corpus = C.verify(lock)
        self.assertEqual(corpus.split_identity(), {"split_version": 2, "partition": saved["partition"]["sha256"]})

    def test_blind_games_are_in_neither_training_nor_selection(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        records = [r for seed in free for r in pair(seed, "A", "A")] + [r for r in pair(5000, "C", "C")]
        data = self.write(records)
        lock = self.tmp_path / "lock.json"
        freeze(lock, data, extra=["--partition", str(self.partition)])
        with quiet():
            corpus = C.verify(lock)
            s = corpus.load()
            train, test, hold_game, admitted, _, split = corpus.divide(s)
        self.assertEqual(sorted(set(split[s.game[train]].tolist())), [C.TRAIN])             # 训练下标里没有盲测局
        self.assertEqual(sorted(set(split[s.game[test]].tolist())), [C.VALIDATION])        # 选模下标只有 validation
        self.assertTrue((hold_game == (split != C.TRAIN)).all())                             # hold_game = 不参与训练的局
        self.assertEqual(int((split == C.BLIND).sum()), 2)
        self.assertEqual(sorted(set(s.seed[s.game[test]].tolist())), seeds_where(True, 1))  # 选模的种子是哈希留出的那个

    def test_the_evaluation_table_reads_validation_and_leaves_the_blind_games_out(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        records = [r for seed in free for r in pair(seed, "A", "A")] + [r for r in pair(5000, "C", "C")]
        data = self.write(records)
        lock = self.tmp_path / "lock.json"
        freeze(lock, data, extra=["--partition", str(self.partition)])
        with quiet():
            corpus = C.verify(lock)
            s = corpus.load()
            hold_game, blind_game = corpus.evaluation_split(s)
        self.assertEqual(sorted(set(s.seed[hold_game].tolist())), seeds_where(True, 1))  # 评估表只读 validation
        self.assertEqual(sorted(set(s.seed[blind_game].tolist())), [5000])                # 盲测家族的局单列，不进表
        self.assertFalse((hold_game & blind_game).any())
        bare_lock = self.tmp_path / "bare.json"
        freeze(bare_lock, self.write(records, name="bare"))
        with quiet():
            bare = C.verify(bare_lock)
            bare_samples = bare.load()
            bare_hold, bare_blind = bare.evaluation_split(bare_samples)
        self.assertEqual(bare_hold.tolist(), B.holdout_mask(bare_samples.seed, bare.mod, bare.below, rule="hash").tolist())
        self.assertFalse(bare_blind.any())                                                  # 不带分区文件时与只按种子切一致

    def test_a_seed_group_never_straddles_partitions(self):
        free = seeds_where(False, 3) + seeds_where(True, 1)
        records = [r for seed in free for r in pair(seed, "A", "A")]
        records += [r for r in pair(free[0], "A", "C")]                                     # 同一种子，另一副牌表在 blind 家族
        data = self.write(records)
        lock = self.tmp_path / "lock.json"
        with self.assertRaisesRegex(ValueError, "a seed straddles partitions") as caught:
            freeze(lock, data, extra=["--partition", str(self.partition)])
        self.assertIn(f"seed {free[0]}: train via 'deck-A'/'deck-A' first 1", str(caught.exception))
        self.assertIn("blind via 'deck-A'/'deck-C' first 1", str(caught.exception))
        self.assertFalse(lock.exists())

    def test_the_swapped_first_game_and_both_seats_stay_together(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        records = []
        for seed in free:
            records += pair(seed, "A", "A", first=1) + pair(seed, "A", "A", first=2)       # 换座局：同种子两种先手
        data = self.write(records)
        lock = self.tmp_path / "lock.json"
        report = freeze(lock, data, extra=["--partition", str(self.partition)])
        self.assertEqual((report["split"]["train"]["seeds"], report["split"]["validation"]["seeds"]), (2, 1))
        self.assertEqual(report["split"]["validation"]["first"], {"1": 2, "2": 2})
        self.assertNotIn("single first", report["split"]["validation"])
        self.assertEqual(report["split"]["validation"]["unpaired first"], [])

    def test_global_first_balance_does_not_hide_unpaired_matchups(self):
        a, b = seeds_where(False, 2)
        c, d = seeds_where(True, 2)
        records = pair(a, "A", "A") + pair(b, "A", "A", first=2)
        records += pair(c, "A", "B") + pair(d, "B", "A", first=2)
        report = freeze(self.tmp_path / "lock.json", self.write(records), extra=["--partition", str(self.partition)])
        row = report["split"]["validation"]
        self.assertNotIn("single first", row)
        self.assertEqual(row["unpaired first"], [
            {"decks": ["deck-A", "deck-B"], "missing first": 2, "seeds": [c]},
            {"decks": ["deck-B", "deck-A"], "missing first": 1, "seeds": [d]}])

    def test_an_unknown_deck_and_a_missing_deck_identity_are_refused_by_name(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        records = [r for seed in free for r in pair(seed, "A", "A")]
        records += pair(free[0] + 7, "A", "nope")
        data = self.write(records)
        lock = self.tmp_path / "lock.json"
        with self.assertRaisesRegex(ValueError, "the deck partition does not cover every game") as caught:
            freeze(lock, data, extra=["--partition", str(self.partition)])
        self.assertIn(f"seed {free[0] + 7} first 1 decks 'deck-A'/'deck-nope': deck 'deck-nope' is not a member of the partition",
                      str(caught.exception))
        blind_record = game(free[0] + 8, 1, "A", "A")
        blind_record["their_deck"] = ""                                                     # 采样时没点名牌表
        second = self.tmp_path / "samples2"
        second.mkdir()
        write_samples(second / "a.ls5", "shard1", [r for seed in free for r in pair(seed, "A", "A")] + [blind_record])
        with self.assertRaisesRegex(ValueError, f"seed {free[0] + 8} first 1 decks 'deck-A'/'': the sample carries no deck identity"):
            freeze(self.tmp_path / "lock2.json", second, extra=["--partition", str(self.partition)])

    def test_a_changed_partition_file_fails_verify_naming_both_digests(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        data = self.write([r for seed in free for r in pair(seed, "A", "A")])
        lock = self.tmp_path / "lock.json"
        freeze(lock, data, extra=["--partition", str(self.partition)])
        before = json.loads(lock.read_text(encoding="utf-8"))["partition"]["sha256"]
        partition_file(self.partition, {**self.FAMILIES, "extra": ("MAGE", "train", ["deck-X"])})
        with self.assertRaisesRegex(ValueError, "corpus differs from lock") as caught:
            with quiet():
                C.verify(lock)
        message = str(caught.exception)
        self.assertIn(f"partition: locked {{\"path\": \"decks.json\", \"sha256\": \"{before}\"}}", message)
        self.assertIn(hashlib.sha256(self.partition.read_bytes()).hexdigest(), message)
        self.assertIn("the partition file changed since the freeze", message)

    def test_a_declared_family_no_admitted_game_plays_is_warned_about(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        data = self.write([r for seed in free for r in pair(seed, "A", "A")])             # 没有 B、C 家族的局
        lock = self.tmp_path / "lock.json"
        report = freeze(lock, data, extra=["--partition", str(self.partition)])
        self.assertEqual((report["split"]["validation"]["games"], report["split"]["blind"]["games"]), (2, 0))
        warnings = report["split"]["warnings"]
        self.assertFalse(any("validation set is empty" in line for line in warnings))         # validation 靠哈希有局，不报空
        self.assertTrue(any("blind families ['shadow-priest']" in line and "the blind set is empty" in line for line in warnings))

    def test_without_the_partition_flag_the_lock_is_the_old_shape(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        data = self.write([r for seed in free for r in pair(seed, "A", "A")])
        lock = self.tmp_path / "lock.json"
        report = freeze(lock, data)
        self.assertNotIn("partition", json.loads(lock.read_text(encoding="utf-8")))
        self.assertEqual(report["split"]["blind"]["games"], 0)


@unittest.skipIf(torch is None, MISSING)
class LockAndParent(LeagueCase):
    FAMILIES = {"boarlock": ("WARLOCK", "train", ["deck-A"]), "shadow-priest": ("PRIEST", "blind", ["deck-C"])}

    def corpus(self, partition=None):
        return C.Corpus((), (), 10, 1, True, "digest", partition)

    def records(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        return [r for seed in free for r in pair(seed, "A", "A")]

    def test_an_edited_lock_names_the_edited_field_and_an_added_file_names_the_file(self):
        data = self.tmp_path / "samples"
        data.mkdir()
        write_samples(data / "a.ls5", "shard1", self.records())
        lock = self.tmp_path / "lock.json"
        freeze(lock, data)
        saved = json.loads(lock.read_text(encoding="utf-8"))
        saved["mod"] = 5
        lock.write_text(json.dumps(saved), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "corpus differs from lock: the lock's own sha256 does not match") as caught:
            with quiet():
                C.verify(lock)
        self.assertIn("a field of the lock was edited (format, sample_format, quality, simulators, models, seats, mod, below, strict,"
                      " rule, partition)", str(caught.exception))
        saved["mod"] = 10
        lock.write_text(json.dumps(saved), encoding="utf-8")
        write_samples(data / "another.ls5", "added", [game(9000, 1, "A", "A")])
        with self.assertRaisesRegex(ValueError, "corpus differs from lock: file another.ls5 in samples was added"):
            with quiet():
                C.verify(lock)

    def test_a_format_1_lock_is_refused_with_the_resample_remedy(self):
        """格式 4 样本冻结过的清单（solostone-corpus/1）在训练前重建时被拒：重采一遍再冻结，不混进一般的字段差别。"""
        data = self.tmp_path / "samples"
        data.mkdir()
        write_samples(data / "a.ls5", "shard1", self.records())
        lock = self.tmp_path / "lock.json"
        freeze(lock, data)
        saved = json.loads(lock.read_text(encoding="utf-8"))
        saved["format"] = "solostone-corpus/1"
        for key in ("sample_format", "quality", "simulators", "models"):
            del saved[key]
        lock.write_text(json.dumps(saved), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "solostone-corpus/1.*resample with the current simulator and refreeze"):
            C.verify(lock)

    def test_check_parent_reads_the_rule_the_version_and_the_partition_digest(self):
        held = C.read_partition(partition_file(self.tmp_path / "decks.json", self.FAMILIES))
        plain, blind = self.corpus(), self.corpus(held)
        legacy = {"split": {"rule": "hash", "mod": 10, "below": 1}}
        plain.check_parent(legacy)                                                            # 旧检查点不带分区，和现行不带分区一样
        plain.check_parent({"split": {"rule": "hash", "mod": 10, "below": 1, **plain.split_identity()}})
        with self.assertRaisesRegex(ValueError, "fitted without a deck partition") as caught:
            blind.check_parent(legacy)
        self.assertIn("blind ['shadow-priest']", str(caught.exception))
        with self.assertRaisesRegex(ValueError, "rule 'mod' \\(seed mod 2 < 1\\)"):
            plain.check_parent({"split": {"rule": "mod", "mod": 2, "below": 1}})
        with self.assertRaisesRegex(ValueError, f"deck partition {held.digest}, this corpus uses none"):
            plain.check_parent({"split": {"rule": "hash", "mod": 10, "below": 1, **identity(held)}})
        other = C.read_partition(partition_file(self.tmp_path / "other.json", {**self.FAMILIES, "x": ("MAGE", "train", ["deck-X"])}))
        with self.assertRaisesRegex(ValueError, f"deck partition {other.digest}, this corpus uses {held.digest}"):
            blind.check_parent({"split": {"rule": "hash", "mod": 10, "below": 1, **identity(other)}})
        with self.assertRaisesRegex(ValueError, "split version 3, this code knows 2"):
            plain.check_parent({"split": {"rule": "hash", "mod": 10, "below": 1, "split_version": 3}})

    def test_fit_records_the_split_identity_and_refuses_a_parent_from_another_partition(self):
        free = seeds_where(False, 2) + seeds_where(True, 1)
        data = self.tmp_path / "samples"
        data.mkdir()
        write_samples(data / "a.ls5", "shard1", [r for seed in free for r in pair(seed, "A", "A")])
        first = partition_file(self.tmp_path / "decks.json", self.FAMILIES)
        lock = self.tmp_path / "lock.json"
        freeze(lock, data, extra=["--partition", str(first)])
        out = self.tmp_path / "model"
        with quiet():
            self.assertEqual(T.main(fit_args(lock, out)), 0)
        split = T.read_checkpoint(out.with_suffix(".pt"))["split"]
        self.assertEqual((split["split_version"], split["partition"], split["rule"]), (2, hashlib.sha256(first.read_bytes()).hexdigest(), "hash"))
        other = partition_file(self.tmp_path / "other.json", {**self.FAMILIES, "x": ("MAGE", "train", ["deck-X"])})
        lock2 = self.tmp_path / "lock2.json"
        freeze(lock2, data, extra=["--partition", str(other)])
        with self.assertRaisesRegex(ValueError, "incompatible --init split") as caught:
            with quiet():
                T.main(fit_args(lock2, self.tmp_path / "second", init=out.with_suffix(".pt")))
        message = str(caught.exception)
        self.assertIn(f"deck partition {split['partition']}, this corpus uses {hashlib.sha256(other.read_bytes()).hexdigest()}", message)
        self.assertIn("blind ['shadow-priest']", message)
        plain = self.tmp_path / "lock3.json"
        freeze(plain, data)
        with self.assertRaisesRegex(ValueError, "this corpus uses none"):
            with quiet():
                T.main(fit_args(plain, self.tmp_path / "third", init=out.with_suffix(".pt")))
        with quiet():                                                                          # 同一分区下续训放行
            self.assertEqual(T.main(fit_args(lock, self.tmp_path / "fourth", init=out.with_suffix(".pt"))), 0)
        with quiet():                                                                          # 不带分区的 fit：split 逐键照旧，不添身份
            self.assertEqual(T.main(fit_args(plain, self.tmp_path / "fifth")), 0)
        self.assertEqual(T.read_checkpoint((self.tmp_path / "fifth.pt"))["split"],
                         {"mod": 10, "below": 1, "fraction": 0.1, "rule": "hash"})
