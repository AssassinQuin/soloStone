"""冻结训练数据。路径相对清单，内容指纹与机器无关。切分先按牌表家族留出（可选的分区文件），其余按整局种子哈希分训练和选模。"""
from collections import Counter
from dataclasses import dataclass
import hashlib
import json
import os
from pathlib import Path

import numpy as np

from . import batches as B
from . import samples as S

PARTITION_FORMAT = "solostone-deck-partition/1"
SPLIT_VERSION = 2                           # 写进检查点的切分规则版本：1 只按种子哈希，2 先按牌表家族留出再按种子哈希
SPLITS = ("train", "validation", "blind")   # 下标即优先级：一局两副牌表分属不同 split 时整局归下标大的
TRAIN, VALIDATION, BLIND = range(len(SPLITS))
_ACTIVE = None                              # 最近一次 verify() 通过的清单；save_model 据此把切分身份写进检查点


def active():
    """最近一次 verify() 通过的清单，没有是 None。fit 的进程里它就是正在训的那份。"""
    return _ACTIVE


@dataclass(frozen=True)
class Partition:
    """牌表分区文件：每副牌表键属于哪个家族、哪个 split。digest 是文件字节的 sha256，换一个字节就是另一份分区，
    续训的检查点按它核对（check_parent）。"""

    path: Path
    digest: str
    source: str
    deck_split: dict                     # 牌表键 → (家族, split)

    def families(self, *splits):
        return sorted({family for family, split in self.deck_split.values() if split in splits})

    def assign(self, samples):
        """每局的家族 split（SPLITS 的下标）。样本里的牌表号必须都在分区里，匹配不上的逐局点名后整份拒绝：
        样本记的是采样时命令行点名的牌表号（deck_id 或牌表代码的指纹），不知道是空串。"""
        mine = [self.deck_split.get(deck) for deck in samples.my_deck]
        theirs = [self.deck_split.get(deck) for deck in samples.their_deck]
        problems, family = [], np.empty(samples.games, dtype=np.int8)
        for g, (a, b) in enumerate(zip(mine, theirs)):
            if a is None or b is None:
                missing = [deck for deck, found in ((samples.my_deck[g], a), (samples.their_deck[g], b)) if found is None]
                why = ("the sample carries no deck identity (empty deck id)" if "" in missing
                       else f"deck {_q(missing[0])} is not a member of the partition")
                problems.append(f"seed {int(samples.seed[g])} first {int(samples.first[g])} decks "
                                f"{_q(samples.my_deck[g])}/{_q(samples.their_deck[g])}: {why}")
                family[g] = -1
            else:
                family[g] = max(SPLITS.index(a[1]), SPLITS.index(b[1]))
        if problems:
            raise ValueError("the deck partition does not cover every game: " + "; ".join(problems[:8])
                             + (f"; and {len(problems) - 8} more" if len(problems) > 8 else ""))
        return family

    def mixed(self, samples):
        """两副牌表分属不同 split 的局，按 split 对计数：整局归了优先级高的一边，报告里要数出来。"""
        rows = Counter()
        for mine, theirs in zip(samples.my_deck, samples.their_deck):
            a, b = self.deck_split[mine][1], self.deck_split[theirs][1]
            if a != b:
                rows["+".join(sorted((a, b)))] += 1
        return dict(sorted(rows.items()))


def read_partition(path) -> Partition:
    """读分区文件并核对形状：格式串、每个家族的 split 名、成员的牌表键在整份文件里唯一。"""
    path = Path(path)
    raw = path.read_bytes()
    try:
        data = json.loads(raw)
    except json.JSONDecodeError as error:
        raise ValueError(f"{path}: not JSON ({error})") from None
    if not isinstance(data, dict) or data.get("format") != PARTITION_FORMAT:
        found = data.get("format") if isinstance(data, dict) else type(data).__name__
        raise ValueError(f"{path}: format {found!r} is not {PARTITION_FORMAT!r}")
    families = data.get("families")
    if not isinstance(families, list) or not families:
        raise ValueError(f"{path}: no families")
    if not isinstance(data.get("gaps", []), list):
        raise ValueError(f"{path}: gaps is not a list")
    deck_split = {}
    for row in families:
        family, split = (row.get("family"), row.get("split")) if isinstance(row, dict) else (None, None)
        if not isinstance(family, str) or not family:
            raise ValueError(f"{path}: a family without a slug: {row!r}")
        if split not in SPLITS:
            raise ValueError(f"{path}: family {family} has split {split!r}, not one of {SPLITS}")
        members = row.get("members")
        if not isinstance(members, list):
            raise ValueError(f"{path}: family {family} has no members list")
        for member in members:
            deck = member.get("deck") if isinstance(member, dict) else None
            if not isinstance(deck, str) or not deck:
                raise ValueError(f"{path}: family {family} has a member without a deck key: {member!r}")
            if deck in deck_split:
                other = deck_split[deck]
                raise ValueError(f"{path}: deck {deck!r} is listed twice, in family {other[0]} ({other[1]}) and in {family} ({split})")
            deck_split[deck] = (family, split)
    if not deck_split:
        raise ValueError(f"{path}: the partition names no deck")
    return Partition(path, hashlib.sha256(raw).hexdigest(), str(data.get("source", "")), deck_split)


def _q(deck) -> str:
    """牌表号在消息里带引号：缓存来的列是 numpy 字符串，f-string 的 !r 不保证带引号，空串更是看不出来。"""
    return repr(str(deck))


def check_games(samples, paths):
    """重复局：同一局（种子、先手、两副牌表、原型对、胜负、回合数、决定数、记录座位全同）在两份文件里各一份。内容相同的文件
    inspect 已按摘要拒了；这里拦的是换了说明文字重新导出的同一局，它会让一局在训练里算两次。用同一 seed、同一牌表、
    同一先手换模型重采的局轨迹不同（胜负、回合数或决定数至少一个变），不会被当成重复。"""
    seat = samples.record_seat()
    counts = np.bincount(samples.game, minlength=samples.games)
    seen = {}
    for g in range(samples.games):
        key = (int(samples.seed[g]), int(samples.first[g]), str(samples.my_deck[g]), str(samples.their_deck[g]), int(samples.mine_arch[g]),
               int(samples.their_arch[g]), int(samples.winner[g]), int(samples.finished[g]), int(samples.turns[g]), int(counts[g]),
               int(seat[g]))
        if key in seen:
            other = seen[key]
            raise ValueError(f"duplicate game: seed {key[0]} first {key[1]} decks {_q(key[2])}/{_q(key[3])} recorded by seat {key[-1]} is in both "
                             f"{paths[samples.source[other]]} and {paths[samples.source[g]]}; a game enters the corpus once")
        seen[key] = g


def bind(samples, family):
    """同一种子的局是一个组（双座、换座局、同源衍生局都共用种子），任何组不许跨分区：一个种子里出现两种家族 split 就拒。"""
    seeds, inverse = np.unique(samples.seed, return_inverse=True)
    codes = np.zeros((len(seeds), len(SPLITS)), dtype=bool)
    codes[inverse, family] = True
    bad = np.flatnonzero(codes.sum(1) > 1)
    if len(bad):
        parts = []
        for i in bad[:5]:
            games = np.flatnonzero(inverse == i)
            parts.append(f"seed {int(seeds[i])}: " + ", ".join(
                f"{SPLITS[int(family[g])]} via {_q(samples.my_deck[g])}/{_q(samples.their_deck[g])} first {int(samples.first[g])}"
                for g in games))
        raise ValueError("a seed straddles partitions; games sharing a seed are one group (both seats, the swapped-first game, derivatives)"
                         " and must stay under one deck split: " + "; ".join(parts))


def game_split(samples, family, mod, below):
    """家族留出之后的其余局按整局种子哈希分训练和选模：家族 train 的局才参与哈希，validation、blind 家族的局整体归各自的分区。"""
    split = family.copy()
    hashed = B.holdout_mask(samples.seed, mod, below, rule="hash")
    split[(family == TRAIN) & hashed] = VALIDATION
    return split


def _empty_reason(side, samples, split, admitted, mod, below, partition):
    admitted_seeds = np.unique(samples.seed[admitted])
    hashed = B.holdout_mask(admitted_seeds, mod, below, rule="hash")
    parts = {name: int(((split == code) & admitted).sum()) for code, name in enumerate(SPLITS)}
    note = ""
    if partition is not None:
        note = (f"; the deck partition holds out validation families {partition.families('validation')}"
                f" and blind families {partition.families('blind')}")
    return (f"empty corpus split: the {side} side has no usable decisions ({parts['train']} training, {parts['validation']} validation,"
            f" {parts['blind']} blind games admitted; the rule splitmix64(seed) mod {mod} < {below} holds out {int(hashed.sum())} of"
            f" {len(admitted_seeds)} admitted seeds{note}). Sample more seeds, whatever their outcome, or change --holdout-frac")


def _unpaired_first(samples, games, seats):
    """按座位还原牌表顺序，两座记录只算一局。只读准入和赛程，不按胜负挑补采种子。"""
    starts = {}
    for g in np.flatnonzero(games):
        decks = (str(samples.my_deck[g]), str(samples.their_deck[g]))
        if seats[g] == 2:
            decks = decks[::-1]
        if seats[g] in (1, 2) and all(decks):
            key = decks, int(samples.first[g])
            starts.setdefault(key, set()).add(int(samples.seed[g]))
    return [{"decks": list(decks), "missing first": 3 - first, "seeds": sorted(missing)}
            for (decks, first), seeds in sorted(starts.items())
            if (missing := seeds - starts.get((decks, 3 - first), set()))]


def split_report(samples, split, admitted, partition):
    """每个分区的局数、种子数、决定数、先手分布。留出侧只有一个先手时把种子列出来：这些种子只采了一种先手，
    分区上的数只读得到先手优势的一侧。"""
    usable = B.usable(samples)
    per_game = np.bincount(samples.game[usable], minlength=samples.games)
    seats = samples.record_seat()
    rows = {}
    for code, name in enumerate(SPLITS):
        games = (split == code) & admitted
        seeds = np.unique(samples.seed[games])
        idx = usable[games[samples.game[usable]]]
        firsts = Counter(int(first) for first in samples.first[games])
        row = {"games": int(games.sum()), "seeds": int(len(seeds)), "decisions": int(per_game[games].sum()),
               "visits": sum(1 for _ in B.visit_rows(samples, idx)),
               "first": {str(first): count for first, count in sorted(firsts.items())},
               "unpaired first": _unpaired_first(samples, games, seats),
               "families": partition.families(name) if partition else []}
        if len(firsts) == 1:
            only = next(iter(firsts))
            row["single first"] = (f"only seat {only} went first in every {name} game (seeds {seeds[:12].tolist()} were sampled with that"
                                   " first player alone); the numbers on this side read one side of the first-player advantage, sample the"
                                   " same seeds with the other first player")
        rows[name] = row
    return rows


def same_names(manifest):
    """跨目录重名：清单按（目录序号、文件名、摘要）区分，机器分得清；报告打印的是「文件名:说明」，人分不清。"""
    where = {}
    for group, name, _ in manifest["files"]:
        where.setdefault(name, []).append(manifest["directories"][group])
    return [f"the file name {name!r} appears in several directories ({', '.join(dirs)}): reports print <name>:<tag> and cannot tell"
            " them apart"
            for name, dirs in sorted(where.items()) if len(dirs) > 1]


def _partition_warnings(rows, partition):
    if partition is None:
        return []
    out = []
    for name in ("validation", "blind"):
        families = partition.families(name)
        if families and not rows[name]["games"]:
            out.append(f"the partition holds out {name} families {families} but no admitted game plays them: the {name} set is empty")
    return out


@dataclass(frozen=True)
class Corpus:
    paths: tuple[Path, ...]
    seats: tuple[int, ...]
    mod: int
    below: int
    strict: bool
    digest: str
    partition_file: Partition | None = None      # 字段不叫 partition：那个名字是方法，fitting.fit 按 corpus.partition(samples) 调它

    def load(self):
        """只从通过清单校验的来源装载，按内容隔离解码缓存。"""
        return S.load(self.paths, seats=self.seats or None, corpus_hash=self.digest)

    def split_identity(self) -> dict:
        """写进检查点的切分身份：规则版本加分区文件的内容摘要。只有带分区文件的清单写（save_model），不带的 split 缺这两个键，
        读作只按种子切。"""
        return {"split_version": SPLIT_VERSION, "partition": self.partition_file.digest if self.partition_file else None}

    def divide(self, samples):
        """切分：先按牌表家族（有分区文件时），再按种子哈希；严格准入整局拒收。返回训练和选模的决定下标、不参与训练的局
        （validation 和 blind）、准入掩码、准入报告和每局的分区号。"""
        check_games(samples, self.paths)
        family = self.partition_file.assign(samples) if self.partition_file else np.full(samples.games, TRAIN, dtype=np.int8)
        bind(samples, family)
        split = game_split(samples, family, self.mod, self.below)
        rest, test, admitted, report = B.sample_partition(samples, split == VALIDATION, strict=self.strict)
        train = rest[split[samples.game[rest]] == TRAIN]
        if not len(train) or not len(test):
            side = "training" if not len(train) else "validation"
            raise ValueError(_empty_reason(side, samples, split, admitted, self.mod, self.below, self.partition_file))
        return train, test, split != TRAIN, admitted, report, split

    def partition(self, samples):
        """冻结预检和训练共用切分、准入与空集检查。hold_game 是不参与训练的局（validation 和 blind），test 只有 validation：
        选轮、早停和迁移探针读的是 test（fitting.fit 的 score 与 probe），盲测局两边都不在。"""
        train, test, hold, admitted, report, _ = self.divide(samples)
        return train, test, hold, admitted, report

    def evaluation_split(self, samples):
        """评估表读的留出局和单列的盲测局：表只读 validation，盲测家族的局既不进表也不进基线胜率。
        不带分区文件时与只按种子切逐局一致。"""
        if self.partition_file is None:
            return B.holdout_mask(samples.seed, self.mod, self.below, rule="hash"), np.zeros(samples.games, dtype=bool)
        split = self.divide(samples)[5]
        return split == VALIDATION, split == BLIND

    def check_parent(self, checkpoint, *, use="--init"):
        """续训和独立评估核对检查点的种子规则、切分版本与分区摘要，避免把检查点见过的牌表当成留出。"""
        split = checkpoint.get("split") or {}
        rule = (split.get("rule"), split.get("mod"), split.get("below"))
        if rule != ("hash", self.mod, self.below):
            raise ValueError(f"incompatible {use} holdout split, possible training leakage: the checkpoint was fitted with rule"
                             f" {rule[0]!r} (seed mod {rule[1]} < {rule[2]}), this corpus holds out rule 'hash' (mod {self.mod} <"
                             f" {self.below})")
        version, digest = split.get("split_version", 1), split.get("partition")
        mine = self.split_identity()
        if version == 1 and digest is None and mine["partition"] is None:
            return                                              # 只按种子切的检查点和不带分区的现行规则一个效果
        held = self.partition_file
        blind = held.families("blind") if held else []
        validation = held.families("validation") if held else []
        if version == 1:
            raise ValueError(f"incompatible {use} split: the checkpoint was fitted without a deck partition (its split carries no"
                             f" partition digest); this corpus holds out blind {blind} and validation {validation}, which training may have included")
        if version != SPLIT_VERSION:
            raise ValueError(f"incompatible {use} split: the checkpoint records split version {version}, this code knows {SPLIT_VERSION}")
        if (digest or None) != mine["partition"]:
            raise ValueError(f"incompatible {use} split: the checkpoint was fitted under deck partition {digest or 'none'}, this corpus"
                             f" uses {mine['partition'] or 'none'}; under a different partition training may include decks this corpus"
                             f" holds out (blind {blind}, validation {validation})")


def inspect(path, directories, seats, mod, below, strict, partition=None):
    """重扫目录以发现增删。每份文件只保留名字、来源序号和内容摘要；有分区文件时清单多一项它的相对路径和内容摘要。
    清单还记样本格式（魔数、缓存的格式版本）和每份文件说明里的 sim=、model= 令牌的集合：冻结清单从这里取模拟器和
    模型摘要，不加新字段。"""
    paths, files, seen, tags = [], [], set(), []
    for group, directory in enumerate(directories):
        inputs = S.files_in(path.parent / directory)
        if not inputs:
            raise ValueError(f"empty corpus directory: {directory}")
        for source in inputs:
            with source.open("rb") as stream:
                digest = hashlib.file_digest(stream, "sha256").hexdigest()
            if digest in seen:
                raise ValueError(f"duplicate corpus content: {source}")
            seen.add(digest)
            files.append([group, source.name, digest])
            paths.append(source)
            tags.append(S.head(source)[2])
    if not files or not 0 < below < mod or type(strict) is not bool:
        raise ValueError("invalid corpus settings")
    tokens = {token for tag in tags for token in tag.split("; ")}
    # 来源闸（REFACTOR F1）：老师判答案的样本不得进训练语料——「answers labelled by」是已退役的 --labeler 接线
    # 写进文件头的标记；现在模拟器本身已造不出这种文件，这道闸拦的是退役前的旧目录回流。
    taught = sorted((source.name, token) for source, tag in zip(paths, tags)
                    for token in tag.split("; ") if token.startswith("answers labelled by"))
    if taught:
        raise ValueError("corpus holds teacher-labelled samples: the judge wiring is retired and demonstration labels must"
                         " not enter self-play training (REFACTOR F1); drop these files - "
                         + "; ".join(f"{name} ({token})" for name, token in taught))
    data = dict(format="solostone-corpus/2", sample_format=S.SAMPLE_FORMAT, quality=S.CACHE_VERSION,
                simulators=sorted(token for token in tokens if token.startswith("sim=")),
                models=sorted(token for token in tokens if token.startswith("model=")),
                files=files, seats=seats, mod=mod, below=below, strict=strict, rule="hash")
    if partition is not None:
        data["partition"] = dict(path=Path(os.path.relpath(partition.path, path.parent)).as_posix(), sha256=partition.digest)
    digest = hashlib.sha256(json.dumps(data, sort_keys=True).encode()).hexdigest()
    corpus = Corpus(tuple(paths), tuple(seats), mod, below, strict, digest, partition)
    return corpus, dict(data, directories=directories, sha256=digest)


def _locked_partition(path, saved):
    entry = saved.get("partition")
    if entry is None:
        return None
    file = path.parent / entry["path"]
    if not file.is_file():
        raise ValueError(f"corpus differs from lock: the partition file {entry['path']} is gone; restore it or refreeze")
    return read_partition(file)


def _differences(saved, current):
    """清单和重扫结果的差别，逐项说出改了什么：文件增删或换了内容、分区文件换了、清单自己的字段被改（摘要对不上）。"""
    out = []
    for key in ("format", "sample_format", "quality", "simulators", "models", "seats", "mod", "below", "strict", "rule"):
        if saved.get(key) != current.get(key):
            out.append(f"{key}: locked {saved.get(key)!r}, now {current.get(key)!r}")
    was = {(group, name): digest for group, name, digest in saved.get("files", [])}
    now = {(group, name): digest for group, name, digest in current.get("files", [])}
    directories = saved.get("directories", [])
    for key in sorted(set(was) | set(now)):
        label = f"{key[1]} in {directories[key[0]] if key[0] < len(directories) else f'directory {key[0]}'}"
        if key not in now:
            out.append(f"file {label} is gone")
        elif key not in was:
            out.append(f"file {label} was added")
        elif was[key] != now[key]:
            out.append(f"file {label} changed content (sha256 {was[key][:12]} locked, {now[key][:12]} now)")
    if saved.get("partition") != current.get("partition"):
        out.append(f"partition: locked {json.dumps(saved.get('partition'))}, now {json.dumps(current.get('partition'))}"
                   " (the partition file changed since the freeze; restore it or refreeze)")
    if not out:
        out.append("the lock's own sha256 does not match its content: a field of the lock was edited (format, sample_format,"
                   " quality, simulators, models, seats, mod, below, strict, rule, partition); refreeze")
    return out


def freeze(path, sources, seats, fraction, strict, partition=None):
    """预检通过才创建清单，拒绝覆盖已有实验。partition 是牌表分区文件（solostone-deck-partition/1），给了就先按家族留出。
    报告里 split 一节按分区列局数、决定数、先手分布和告警。"""
    if path.exists():
        raise FileExistsError(path)
    directories = [Path(os.path.relpath(source, path.parent)).as_posix() for source in sources]
    held = read_partition(partition) if partition else None
    corpus, manifest = inspect(path, directories, seats, *B.split_rule(fraction), strict, held)
    samples = corpus.load()
    train, test, _, admitted, report, split = corpus.divide(samples)
    counts = {}
    for name, idx in (("train", train), ("holdout", test)):
        counts[name] = dict(decisions=len(idx), visits=sum(1 for _ in B.visit_rows(samples, idx)))
    rows = split_report(samples, split, admitted, held)
    warnings = [row["single first"] for row in rows.values() if row.get("single first")]
    warnings += _partition_warnings(rows, held) + same_names(manifest)
    summary = dict(rule="hash", mod=corpus.mod, below=corpus.below, split_version=SPLIT_VERSION, partition=manifest.get("partition"),
                   mixed=held.mixed(samples) if held else {}, warnings=warnings, **rows)
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("x", encoding="utf-8") as stream:
        json.dump(manifest, stream, indent=2)
    return dict(sha256=corpus.digest, files=len(corpus.paths), admission=report, **counts, split=summary)


def verify(path):
    """训练前重建清单，任何不一致均中止，并说出是哪一项。通过后这份清单成为 active()，save_model 从它取切分身份。
    格式 4 样本（清单 solostone-corpus/1，没有决定头的质量块）冻结过的清单在这里就拒：重采一遍再冻结。"""
    global _ACTIVE
    saved = json.loads(path.read_text(encoding="utf-8"))
    if saved.get("format") == "solostone-corpus/1":
        raise ValueError("corpus differs from lock: format: locked 'solostone-corpus/1' (format-4 samples without the per-decision"
                         " quality block), now 'solostone-corpus/2'; resample with the current simulator and refreeze")
    held = _locked_partition(path, saved)
    corpus, current = inspect(path, saved["directories"], saved["seats"], saved["mod"], saved["below"], saved["strict"], held)
    if current != saved:
        raise ValueError("corpus differs from lock: " + "; ".join(_differences(saved, current)))
    _ACTIVE = corpus
    return corpus
