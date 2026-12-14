"""读样本文件（格式 solostone-samples/1，写它的是 sim/league/Samples.cs），整理成数组。

文件是小端的。开头：8 个字节 "LSAMPLE1"，每行几个数（int），词表（int 张数，每张一个 .NET BinaryWriter 的串：
7 位编码的长度加 UTF-8），这一个文件的说明（串）。然后一局接一局：序号、打完了没有、赢家、回合数、记下的决定数、
8 个每局统计、决定数，再是一个决定接一个决定：48 个字节的头（一局里第几个决定、谁的、第几回合、种类（0 换牌，1 普通）、
答案、阶段、策略当时报的胜率（单精度）、手牌、我的随从、对方的随从、计数、动作各几行），然后是这个决定全部行的
卡牌序号（int）、全部行的第二张卡（int）、全部的数（每行 16 个 short）。头和行是一个决定一个决定挨着的，不是先写完所有的头。

答案：普通决定是合法清单里的下标，没有答案是 -1；换牌是手牌各行的「留」压成的位。
"""
from __future__ import annotations

import struct
from dataclasses import dataclass
from pathlib import Path

import numpy as np

MAGIC = b"LSAMPLE1"
FIXED_ROWS = 7
WIDTH = 16
STATS = 8
KINDS = 12

# 每个决定开头的 12 个数（行数不在里面）
HEAD = np.dtype([("step", "<i4"), ("seat", "<i4"), ("turn", "<i4"), ("kind", "<i4"), ("label", "<i4"), ("phase", "<i4"),
                 ("value", "<f4"), ("hand", "<i4"), ("mine", "<i4"), ("theirs", "<i4"), ("counts", "<i4"), ("actions", "<i4")])
DECISIONS = ("label", "phase", "kind", "seat", "turn", "value", "hand", "mine", "theirs", "counts", "actions")
HEAD_BYTES = HEAD.itemsize                  # 48
ROW_BYTES = 8 + 2 * WIDTH                   # 一行在文件里占的字节：卡牌序号和第二张卡各 4 个，数 16 个各 2 个


@dataclass
class Samples:
    """几份样本文件合在一起的数组。下标 D 是决定，R 是行，G 是局。"""

    vocab: list
    tag: str
    card: np.ndarray     # int16 [R]：这一行的卡在词表里的序号，没有卡是 -1
    card2: np.ndarray    # int16 [R]：动作行的第二张卡
    num: np.ndarray      # int16 [R, 16]
    start: np.ndarray    # int64 [D + 1]：每个决定从第几行开始
    hand: np.ndarray     # int16 [D]
    mine: np.ndarray
    theirs: np.ndarray
    counts: np.ndarray
    actions: np.ndarray
    label: np.ndarray    # int32 [D]：合法清单里的下标，没有答案是 -1
    phase: np.ndarray    # int8 [D]
    kind: np.ndarray     # int8 [D]：0 换牌，1 普通
    seat: np.ndarray     # int8 [D]
    turn: np.ndarray     # int16 [D]
    value: np.ndarray    # float32 [D]：策略当时报的胜率；没报（退回了贪心）是 nan
    game: np.ndarray     # int32 [D]：属于第几局
    source: np.ndarray   # int16 [G]：这一局来自第几份文件（给「留出的局只从第一批文件取」用）
    winner: np.ndarray   # int8 [G]
    finished: np.ndarray  # int8 [G]
    turns: np.ndarray    # int16 [G]
    stats: np.ndarray    # int32 [G, 8]

    @property
    def decisions(self) -> int:
        return len(self.label)

    @property
    def rows(self) -> int:
        return len(self.card)

    def lengths(self) -> np.ndarray:
        """每个决定有几行。"""
        return np.diff(self.start)

    def row_kinds(self) -> np.ndarray:
        """每一行的种类（int8 [R]），由各段的行数推出来，和 Observation.Kind 一样。"""
        lengths = self.lengths()
        position = np.arange(self.rows, dtype=np.int64) - np.repeat(self.start[:-1], lengths)
        hand, mine, theirs, counts = (np.repeat(block, lengths) for block in (self.hand, self.mine, self.theirs, self.counts))
        return row_kinds(position, hand, mine, theirs, counts)

    def action_start(self) -> np.ndarray:
        """每个决定的动作段在它自己的行里从第几行开始（模型那边的行号，不是整个数组的）。答案从这里数起。"""
        return FIXED_ROWS + self.hand + self.mine + self.theirs + self.counts

    def outcome(self) -> np.ndarray:
        """每个决定的主角最后赢了没有：1 赢，0 输，没打完或平局是 nan。"""
        won = self.winner[self.game] == self.seat
        lost = (self.winner[self.game] != 0) & ~won
        done = self.finished[self.game] == 1
        out = np.full(self.decisions, np.nan, dtype=np.float32)
        out[done & won] = 1.0
        out[done & lost] = 0.0
        return out


def row_kinds(position, hand, mine, theirs, counts) -> np.ndarray:
    """每一行的种类：position 是这一行在它的决定里排第几，其余是这个决定各段有几行。前 7 行依次是 0 到 6。"""
    after_hand = FIXED_ROWS + hand
    after_mine = after_hand + mine
    after_theirs = after_mine + theirs
    after_counts = after_theirs + counts
    return np.where(position < FIXED_ROWS, position,
                    np.where(position < after_hand, 7,
                             np.where(position < after_mine, 8,
                                      np.where(position < after_theirs, 9,
                                               np.where(position < after_counts, 10, 11))))).astype(np.int8)


def _string(data, at: int) -> tuple[bytes, int]:
    """.NET BinaryWriter 的串：7 位编码的长度，然后内容。"""
    length = 0
    shift = 0
    while True:
        byte = data[at]
        at += 1
        length |= (byte & 0x7F) << shift
        if not byte & 0x80:
            break
        shift += 7
    return bytes(data[at:at + length]), at + length


def _int32(data, at: int) -> tuple[int, int]:
    return struct.unpack_from("<i", data, at)[0], at + 4


def _empty():
    return (np.zeros(0, dtype=HEAD), np.zeros(0, dtype=np.int16), np.zeros(0, dtype=np.int16), np.zeros((0, WIDTH), dtype=np.int16))


def _decisions(data, at: int, count: int):
    """一局的决定：头（HEAD 的拷贝）和拼好的三个数组（卡、第二张卡、数），还有读完以后的位置。
    每个决定是头、这个决定全部行的卡、全部行的第二张卡、全部的数。"""
    if count == 0:
        return (*_empty(), at)
    heads, cards, seconds, numbers = [], [], [], []
    for _ in range(count):
        head = np.frombuffer(data, dtype=HEAD, count=1, offset=at)[0]
        n = int(head["hand"]) + int(head["mine"]) + int(head["theirs"]) + int(head["counts"]) + int(head["actions"]) + FIXED_ROWS
        try:
            block = np.frombuffer(data, dtype=np.uint8, count=n * ROW_BYTES, offset=at + HEAD_BYTES)
        except ValueError as error:
            raise ValueError(f"the file ends inside a decision that claims {n} rows ({error})") from None
        cards.append(block[:4 * n].view("<i4"))
        seconds.append(block[4 * n:8 * n].view("<i4"))
        numbers.append(block[8 * n:].view("<i2").reshape(n, WIDTH))
        heads.append(head)
        at += HEAD_BYTES + n * ROW_BYTES
    return np.array(heads, dtype=HEAD), np.concatenate(cards).astype(np.int16), np.concatenate(seconds).astype(np.int16), np.concatenate(numbers), at


def read(path: str | Path, vocab_out: list | None = None, source: int = 0) -> tuple[list, str, dict]:
    """读一份文件：词表、说明、各列。source 是这一份的序号，记在它的每一局上。整个文件先读进内存（一份一两百兆）。"""
    path = Path(path)
    data = path.read_bytes()
    columns = dict(card=[], card2=[], num=[], game=[], source=[], winner=[], finished=[], turns=[], stats=[], **{key: [] for key in DECISIONS})
    if data[:8] != MAGIC:
        raise ValueError(f"{path}: not a solostone-samples/1 file")
    width, at = _int32(data, 8)
    if width != WIDTH:
        raise ValueError(f"{path}: {width} numbers per row, this reader knows {WIDTH}")
    count, at = _int32(data, at)
    vocab = []
    for _ in range(count):
        text, at = _string(data, at)
        vocab.append(text.decode("utf-8"))
    tag, at = _string(data, at)
    game = 0
    try:
        while at < len(data):
            at += 4                                  # 序号
            finished, at = _int32(data, at)
            winner, at = _int32(data, at)
            turns, at = _int32(data, at)
            at += 4                                  # 记下的决定数
            stats = np.frombuffer(data, dtype="<i4", count=STATS, offset=at).copy()
            at += STATS * 4
            count, at = _int32(data, at)
            head, cards, seconds, numbers, at = _decisions(data, at, count)
            columns["card"].append(cards)
            columns["card2"].append(seconds)
            columns["num"].append(numbers)
            for key in DECISIONS:
                columns[key].append(head[key])
            columns["game"].append(np.full(count, game, dtype=np.int32))
            columns["source"].append(np.array([source], dtype=np.int16))
            columns["winner"].append(np.array([winner], dtype=np.int8))
            columns["finished"].append(np.array([finished], dtype=np.int8))
            columns["turns"].append(np.array([turns], dtype=np.int16))
            columns["stats"].append(stats[None, :])
            game += 1
    except (ValueError, struct.error) as error:
        raise ValueError(f"{path}: the games stop at byte {at} of {len(data)} ({error}): the layout is not the one this reader knows,"
                         " or the file is cut") from None
    if at != len(data):
        raise ValueError(f"{path}: the games end at byte {at} of {len(data)}: the layout is not the one this reader knows")
    if vocab_out is not None and not vocab_out:
        vocab_out.extend(vocab)
    return vocab, tag.decode("utf-8"), columns


def load(paths, seats=None) -> Samples:
    """读几份文件，合成一个 Samples。seats 给了就只要这几个座位的决定（1、2）。"""
    paths = [paths] if isinstance(paths, (str, Path)) else list(paths)
    if not paths:
        raise ValueError("no sample files")
    vocab: list = []
    pieces = []
    tags = []
    for source, path in enumerate(paths):
        table, tag, columns = read(path, vocab, source)
        if table != vocab:
            raise ValueError(f"{path}: its vocabulary differs from the first file's")
        tags.append(f"{Path(path).name}:{tag}")
        pieces.append(columns)
    # 每个决定的列接成一串；局号在各份文件之间接下去。行是按局拼好的，每个决定从第几行开始由各段的行数算。
    per = {key: np.concatenate([np.concatenate(piece[key]) for piece in pieces]) for key in DECISIONS}
    games, offset = [], 0
    for piece in pieces:
        games.append(np.concatenate(piece["game"]) + offset)
        offset += len(piece["winner"])
    game = np.concatenate(games)
    card, card2, num = (flatten([item for piece in pieces for item in piece[key]]) for key in ("card", "card2", "num"))
    segments = ("hand", "mine", "theirs", "counts", "actions")
    lengths = sum(per[key].astype(np.int64) for key in segments) + FIXED_ROWS
    start = np.concatenate([[0], np.cumsum(lengths)]).astype(np.int64)
    if seats:
        keep = np.isin(per["seat"], list(seats))
        if not keep.all():
            rows = np.repeat(keep, lengths)
            card, card2, num = card[rows], card2[rows], num[rows]
            per = {key: value[keep] for key, value in per.items()}
            game = game[keep]
            start = np.concatenate([[0], np.cumsum(lengths[keep])]).astype(np.int64)
    return Samples(
        vocab=vocab, tag="; ".join(tags), card=card, card2=card2, num=num, start=start,
        hand=per["hand"].astype(np.int16), mine=per["mine"].astype(np.int16), theirs=per["theirs"].astype(np.int16),
        counts=per["counts"].astype(np.int16), actions=per["actions"].astype(np.int16),
        label=per["label"].astype(np.int32), phase=per["phase"].astype(np.int8), kind=per["kind"].astype(np.int8),
        seat=per["seat"].astype(np.int8), turn=per["turn"].astype(np.int16), value=per["value"].astype(np.float32),
        game=game.astype(np.int32),
        source=np.concatenate([item for piece in pieces for item in piece["source"]]).astype(np.int16),
        winner=np.concatenate([item for piece in pieces for item in piece["winner"]]).astype(np.int8),
        finished=np.concatenate([item for piece in pieces for item in piece["finished"]]).astype(np.int8),
        turns=np.concatenate([item for piece in pieces for item in piece["turns"]]).astype(np.int16),
        stats=np.concatenate([item for piece in pieces for item in piece["stats"]]).astype(np.int32),
    )


def flatten(items: list) -> np.ndarray:
    """很多个小数组接成一个大数组；空列表给一个空的 int16。"""
    return np.concatenate(items) if items else np.zeros(0, dtype=np.int16)
