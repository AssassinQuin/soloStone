"""读回 solostone-samples/5（.ls5）样本文件，做自洽对账（不变值⑪）。

格式以 sim/league/Samples.cs 的 SampleWriter / SampleSet 为准；这里只用标准库（struct），不引 numpy。
parse()/readback() 返回一个 Reconciliation：
- 头部：每行几个数、卡表词表、原型词表的条数、说明；
- 每一局：块头、决定列表（每局的决定数、状态行数、动作行数、结果格；每个决定带格式 5 的质量块 q_*）；
- 文件尾的九个数；
- mismatches：文件尾计数和实际对不上的地方、一局的步数和决定数对不上的地方、非法的赢家/结果格、质量块的旗标和计数
  对不上（拒答旗标 ⇔ refused > 0、填充旗标 ⇒ dead > 0、词表旗标 ⇔ unindexed > 0、没有尝试的普通决定不带搜索出口
  旗标）、-2 决定的访问数和质量块对不上（回传了就有访问、没回传就没有访问；文件说明不带 gumbel=1 时 visits 是
  原始访问数，和 completed 相等——Gumbel 开时是改进策略的量化计数，和回传数没有等式）。

质量块本身不守恒（attempts != completed + refused + dead + voided）、计数为负、旗标位不在已知集合里，和结构错误一样
抛 FormatError。

结构本身读不下去（魔数不对、截断、状态行块或动作块的行数和头对不上、文件尾不正好结束文件）抛
FormatError（ValueError 的子类）。

结果格：一局打完了（finished == 1）时，按这个决定的座位算：赢 1、输 0、平（winner == 0）0.5；
没打完的局没有结果格（None）。

命令行：python tools/league/train/readback.py <path> [<path> ...]
退出码 0 = 全部对账通过，1 = 有对账不符，2 = 文件结构读不下去。
"""
from __future__ import annotations

import argparse
import struct
import sys
from dataclasses import dataclass, field
from pathlib import Path

MAGIC = b"LSAMPLE5"
WIDTH = 16
STATS = 8
PROFILE_LEN = 52
FIXED_ROWS = 18          # Observation.FixedRows
ACTIVATION_ROWS = 1      # Observation.ActivationRows
HEAD_BYTES = 84          # 21 个数：格式 4 的 13 个（6 个 int、单精度 win 率、6 个 int）加格式 5 的质量块 8 个 int
STATE_ROW_BYTES = 12 + 2 * WIDTH     # 卡、第二张卡、原型序号各 4 字节，加 16 个 short
ACTION_ROW_BYTES = 8 + 2 * WIDTH     # 卡、第二张卡各 4 字节，加 16 个 short（没有原型列）
TRAILER_FIELDS = ("games_unfinished", "games_crashed", "games", "decisions", "rollouts",
                  "rollout_crashed", "rollout_unfinished", "game_ms", "label_ms")

# 与 Samples.cs 的 SampleQuality 对应。最低位仍是 finished。
QUALITY_KNOWN = 2
QUALITY_CRASHED = 4
QUALITY_BLANK_PLAYED = 8
QUALITY_REPLAY_UNALIGNED = 16
QUALITY_SEARCH_FALLBACK = 32
QUALITY_SEARCH_AUDITED = 64
QUALITY_SEARCH_REFUSED = 128
QUALITY_SEARCH_FAULT = 256
QUALITY_SEARCH_OVERFLOW = 512
QUALITY_SEARCH_VOCAB_MISSING = 1024   # 这局至少一个搜索决定的根观察里有词表外的卡（①类，严格准入隔离）
QUALITY_SEARCH_PADDING = 2048         # 至少一个搜索决定出了死路或截断出口（③类填充，不回传）
QUALITY_SEARCH_ILLEGAL = 4096         # 至少一个搜索决定里网络给的值不在 [0,1]（④类，作废）
QUALITY_ISSUES = (QUALITY_SEARCH_FALLBACK | QUALITY_CRASHED | QUALITY_BLANK_PLAYED | QUALITY_REPLAY_UNALIGNED
                  | QUALITY_SEARCH_REFUSED | QUALITY_SEARCH_FAULT | QUALITY_SEARCH_OVERFLOW
                  | QUALITY_SEARCH_VOCAB_MISSING | QUALITY_SEARCH_PADDING | QUALITY_SEARCH_ILLEGAL)

# 与 Samples.cs 的 DecisionQualityFlags 对应（决定头 q_flags 的位序）
Q_VOCAB_MISSING, Q_UNSEEN_ROOT, Q_REFUSED_LEAF, Q_DEAD_END, Q_TRUNCATED, Q_ILLEGAL, Q_FALLBACK, Q_OVERFLOW = (
    1, 2, 4, 8, 16, 32, 64, 128)
Q_GUARDED, Q_KEEP_ALL, Q_UNIFORM_PRIOR = 256, 512, 1024
Q_ALL = (Q_VOCAB_MISSING | Q_UNSEEN_ROOT | Q_REFUSED_LEAF | Q_DEAD_END | Q_TRUNCATED | Q_ILLEGAL | Q_FALLBACK
         | Q_OVERFLOW | Q_GUARDED | Q_KEEP_ALL | Q_UNIFORM_PRIOR)


def game_status(status: int) -> tuple[int, int]:
    """拆出原来的 finished 位和逐局质量标志。旧文件的质量为零。"""
    quality = status & ~1
    if quality and (not quality & QUALITY_KNOWN or quality & ~(QUALITY_KNOWN | QUALITY_SEARCH_AUDITED | QUALITY_ISSUES)):
        raise FormatError(f"invalid game status {status}")
    return status & 1, quality
TRAILER_BYTES = 7 * 4 + 2 * 8       # 哨兵 -1 之后的 7 个 int 加两个 long


class FormatError(ValueError):
    """文件不是这个读者认识的 solostone-samples/5 布局，或者被截断了。"""


@dataclass
class Decision:
    step: int
    seat: int
    turn: int
    kind: int
    label: int
    phase: int
    value: float
    hand: int
    mine: int
    theirs: int
    counts: int
    actions: int
    rollouts: int
    rows: int
    action_rows: int
    visits: list[int] | None = None
    finish: int = 0
    threat: int = 0
    crash: int = 0
    unfinished: int = 0
    outcome: float | None = None
    # 格式 5 的质量块：搜索的尝试数按出口分账（守恒 attempts == completed + refused + dead + voided），非搜索座位全 0
    q_flags: int = 0
    q_attempts: int = 0
    q_completed: int = 0
    q_refused: int = 0
    q_voided: int = 0
    q_fault: int = 0
    q_dead: int = 0
    q_unindexed: int = 0

    @property
    def mulligan(self) -> bool:
        return self.kind == 0

    @property
    def labelled(self) -> bool:
        return self.rollouts > 0

    @property
    def label_valid(self) -> bool:
        """崩了的加没打完的没超过一半，标签可信（12-16 设计第 3 节）。"""
        return self.rollouts > 0 and (self.crash + self.unfinished) * 2 <= self.rollouts

    @property
    def refused(self) -> bool:
        """碰过不计有效票的出口（四类拒答、填充、退回）：它的 value 和改进策略计数不是搜索的判断。"""
        return bool(self.q_flags & (Q_VOCAB_MISSING | Q_UNSEEN_ROOT | Q_REFUSED_LEAF | Q_DEAD_END | Q_TRUNCATED
                                    | Q_ILLEGAL | Q_FALLBACK))


@dataclass
class Game:
    index: int
    finished: int
    winner: int
    turns: int
    steps: int
    mine_arch: int
    their_arch: int
    mine_profile: list[int]
    stats: list[int]
    seed: int
    first: int
    mine_deck: str
    their_deck: str
    trace: list[tuple[int, int]]
    decisions: list[Decision] = field(default_factory=list)

    @property
    def decision_count(self) -> int:
        return len(self.decisions)

    @property
    def rows(self) -> int:
        return sum(decision.rows for decision in self.decisions)

    @property
    def action_rows(self) -> int:
        return sum(decision.action_rows for decision in self.decisions)

    @property
    def outcome_cells(self) -> list[float]:
        return [decision.outcome for decision in self.decisions if decision.outcome is not None]


@dataclass
class Reconciliation:
    path: str | None
    width: int
    vocab: list[str]
    archetypes: list[str]          # 原型词表的名字，按文件里的次序
    tag: str
    games: list[Game]
    trailer: dict[str, int]
    mismatches: list[str] = field(default_factory=list)

    @property
    def ok(self) -> bool:
        return not self.mismatches

    @property
    def game_count(self) -> int:
        return len(self.games)

    @property
    def decision_count(self) -> int:
        return sum(game.decision_count for game in self.games)

    @property
    def rows(self) -> int:
        """所有决定的状态行数（没有动作行）。"""
        return sum(game.rows for game in self.games)

    @property
    def action_rows(self) -> int:
        return sum(game.action_rows for game in self.games)

    @property
    def per_game_decisions(self) -> list[int]:
        return [game.decision_count for game in self.games]

    @property
    def outcome_cells(self) -> list[float]:
        return [value for game in self.games for value in game.outcome_cells]

    @property
    def outcome_values(self) -> list[float]:
        return sorted(set(self.outcome_cells))

    def summary(self) -> str:
        outcomes = ", ".join(f"{value:g}" for value in self.outcome_values) or "none"
        summary = (f"{self.path}: {self.game_count} game(s), {self.decision_count} decision(s), "
                   f"{self.rows} state row(s), {self.action_rows} action row(s), outcomes {{{outcomes}}}")
        labels = [d for game in self.games for d in game.decisions if d.labelled]
        if labels:
            void = sum(not d.label_valid for d in labels)
            rollouts = sum(d.rollouts for d in labels)
            crashed = sum(d.crash for d in labels)
            unfinished = sum(d.unfinished for d in labels)
            completed = rollouts - crashed - unfinished
            summary += (f"; {len(labels)} decisions labelled, {void} void; rollouts {rollouts} "
                        f"(completed {completed}, crashed {crashed}, unfinished {unfinished})")
        return summary


class _Reader:
    """小端二进制读者，位置越界就报 FormatError（带文件和字节位置）。"""

    def __init__(self, data: bytes, path):
        self.data = data
        self.path = path
        self.at = 0

    @property
    def remaining(self) -> int:
        return len(self.data) - self.at

    def take(self, count: int) -> bytes:
        if count < 0 or self.at + count > len(self.data):
            raise FormatError(f"{self.path}: the file ends at byte {len(self.data)} where the format expects"
                              f" {count} more byte(s) at byte {self.at}")
        chunk = self.data[self.at:self.at + count]
        self.at += count
        return chunk

    def skip(self, count: int) -> None:
        self.take(count)

    def i32(self) -> int:
        return struct.unpack("<i", self.take(4))[0]

    def i32s(self, count: int) -> list[int]:
        if count == 0:
            return []
        return list(struct.unpack(f"<{count}i", self.take(4 * count)))

    def i16s(self, count: int) -> list[int]:
        if count == 0:
            return []
        return list(struct.unpack(f"<{count}h", self.take(2 * count)))

    def f32(self) -> float:
        return struct.unpack("<f", self.take(4))[0]

    def string(self) -> str:
        """.NET BinaryWriter 的串：7 位编码的长度（字节数），然后 UTF-8 内容。"""
        length = 0
        shift = 0
        while True:
            byte = self.take(1)[0]
            length |= (byte & 0x7F) << shift
            if not byte & 0x80:
                break
            shift += 7
            if shift > 28:
                raise FormatError(f"{self.path}: a string length prefix at byte {self.at} runs past 32 bits")
        raw = self.take(length)
        try:
            return raw.decode("utf-8")
        except UnicodeDecodeError as error:
            raise FormatError(f"{self.path}: a string at byte {self.at - length} is not UTF-8 ({error})") from None


def parse(data: bytes, path: str | Path = "<bytes>") -> Reconciliation:
    """照格式 5 读整个字节串，核对结构并返回对账结果；结构读不下去抛 FormatError。"""
    reader = _Reader(bytes(data), path)
    if data[:len(MAGIC)] != MAGIC:
        magic = bytes(data[:8])
        older = {b"LSAMPLE4": "4", b"LSAMPLE3": "3", b"LSAMPLE2": "2"}.get(magic)
        if older == "4":
            raise FormatError(f"{path}: not a solostone-samples/5 file: it holds solostone-samples/4, which is no longer read"
                              " (the per-decision quality block was added in format 5) - resample with the current simulator")
        tail = f": it holds solostone-samples/{older}, which is no longer read" if older else ""
        raise FormatError(f"{path}: not a solostone-samples/5 file{tail} (magic {magic!r})")
    reader.skip(len(MAGIC))
    width = reader.i32()
    if width != WIDTH:
        raise FormatError(f"{path}: {width} numbers per row, this reader knows {WIDTH}")
    vocab = [reader.string() for _ in range(reader.i32())]
    archetype_count = reader.i32()
    archetype_names = []
    for _ in range(archetype_count):
        archetype_names.append(reader.string())
        reader.string()                    # 职业
        reader.i32()                       # 占比（万分比）
        reader.i16s(PROFILE_LEN)           # 卡组画像
    tag = reader.string()

    games: list[Game] = []
    while True:
        if reader.remaining == 0:
            raise FormatError(f"{path}: the file has no trailer; it is cut after {len(games)} game(s)")
        index = reader.i32()
        if index == -1:
            break
        finished, winner, turns, steps, mine_arch, their_arch = (
            reader.i32(), reader.i32(), reader.i32(), reader.i32(), reader.i32(), reader.i32())
        finished, _ = game_status(finished)
        mine_profile = reader.i16s(PROFILE_LEN)
        stats = reader.i32s(STATS)
        seed, first = reader.i32(), reader.i32()
        if first not in (0, 1, 2):
            raise FormatError(f"{path}: game {index}: the first player is 0 (unknown), 1 or 2, not {first}")
        mine_deck, their_deck = reader.string(), reader.string()
        trace_count = reader.i32()
        if trace_count < 0:
            raise FormatError(f"{path}: game {index}: negative trace count {trace_count}")
        trace: list[tuple[int, int]] = []
        last_card = -1
        for i in range(trace_count):
            card, copies = reader.i32(), reader.i32()
            if copies < 1:
                raise FormatError(f"{path}: game {index}: trace entry {i} has {copies} copies")
            if card <= last_card:
                raise FormatError(f"{path}: game {index}: trace entry {i} (card {card}) does not ascend"
                                  f" strictly past card {last_card}")
            last_card = card
            trace.append((card, copies))
        decision_count = reader.i32()
        if decision_count < 0:
            raise FormatError(f"{path}: game {index}: negative decision count {decision_count}")
        decisions = [_read_decision(reader, index) for _ in range(decision_count)]
        games.append(Game(index=index, finished=finished, winner=winner, turns=turns, steps=steps,
                          mine_arch=mine_arch, their_arch=their_arch, mine_profile=mine_profile,
                          stats=stats, seed=seed, first=first, mine_deck=mine_deck,
                          their_deck=their_deck, trace=trace, decisions=decisions))

    if reader.remaining < TRAILER_BYTES:
        raise FormatError(f"{path}: the trailer is cut (the file ends inside the trailer)")
    if reader.remaining != TRAILER_BYTES:
        raise FormatError(f"{path}: the file has {reader.remaining - TRAILER_BYTES} byte(s) after the trailer")
    values = struct.unpack_from("<7i2q", reader.data, reader.at)
    reader.skip(TRAILER_BYTES)
    trailer = dict(zip(TRAILER_FIELDS, values))

    mismatches: list[str] = []
    # 模拟器只在 Gumbel 根目标开着时往说明里追加 gumbel=1（Sampling.cs）；没有这个标记时 -2 决定的 visits 是原始访问数，
    # 和回传数相等。开着时是改进策略的量化计数（×256 取整），和回传数没有等式，只核「回传了就有访问、没回传就没有访问」。
    raw_visits = "gumbel=1" not in tag
    for game in games:
        if game.winner not in (0, 1, 2):
            mismatches.append(f"game {game.index}: winner {game.winner} is not 0, 1 or 2")
        if game.steps != game.decision_count:
            mismatches.append(f"game {game.index}: the block says {game.steps} steps and holds"
                              f" {game.decision_count} decisions")
        if game.finished == 1:
            for decision in game.decisions:
                if game.winner == 0:
                    decision.outcome = 0.5
                elif game.winner == decision.seat:
                    decision.outcome = 1.0
                else:
                    decision.outcome = 0.0
                if decision.outcome not in (0.0, 0.5, 1.0):
                    mismatches.append(f"game {game.index}, decision {decision.step}: outcome cell"
                                      f" {decision.outcome} is not 0, 0.5 or 1")
        for decision in game.decisions:
            where = f"game {game.index}, decision {decision.step}"
            if decision.q_attempts != decision.q_completed + decision.q_refused + decision.q_dead + decision.q_voided:
                mismatches.append(f"{where}: the quality block does not add up ({decision.q_attempts} attempts,"
                                  f" {decision.q_completed} completed, {decision.q_refused} refused, {decision.q_dead} dead,"
                                  f" {decision.q_voided} voided)")
            if (decision.q_flags & Q_REFUSED_LEAF and decision.q_refused == 0) or (decision.q_refused and not decision.q_flags & Q_REFUSED_LEAF):
                mismatches.append(f"{where}: the refused-leaf flag and the refused count disagree"
                                  f" (flags {decision.q_flags}, refused {decision.q_refused})")
            if (decision.q_flags & (Q_DEAD_END | Q_TRUNCATED)) and decision.q_dead == 0:
                mismatches.append(f"{where}: a padding flag is set with no dead-end or truncated slot (flags {decision.q_flags})")
            if (decision.q_flags & Q_VOCAB_MISSING) != (decision.q_unindexed > 0):
                mismatches.append(f"{where}: the vocabulary flag and the unindexed count disagree"
                                  f" (flags {decision.q_flags}, unindexed {decision.q_unindexed})")
            # 换牌不搜索，换牌头的 unseen_root 是换牌头拒答造成的全留，不算；普通决定没有尝试就不该带搜索出口的旗标。
            if decision.kind == 1 and decision.q_attempts == 0 and decision.q_flags & (Q_REFUSED_LEAF | Q_DEAD_END | Q_TRUNCATED | Q_ILLEGAL | Q_FALLBACK | Q_UNSEEN_ROOT):
                mismatches.append(f"{where}: a decision without search attempts carries a search outcome flag ({decision.q_flags})")
            if decision.label == -2 and decision.visits is not None:
                if raw_visits and sum(decision.visits) != decision.q_completed:
                    mismatches.append(f"{where}: the visit counts add up to {sum(decision.visits)}, the quality block completed"
                                      f" {decision.q_completed}")
                if decision.q_completed == 0 and any(decision.visits):
                    mismatches.append(f"{where}: the search completed nothing but the visit counts are not all zero")
                if decision.q_completed > 0 and not any(decision.visits):
                    mismatches.append(f"{where}: the search completed {decision.q_completed} simulations but every visit count is 0")

    actual = {
        "games_unfinished": sum(1 for game in games if game.finished == 0),
        "games": len(games),
        "decisions": sum(game.decision_count for game in games),
        "rollouts": sum(decision.rollouts for game in games for decision in game.decisions),
        "rollout_crashed": sum(decision.crash for game in games for decision in game.decisions),
        "rollout_unfinished": sum(decision.unfinished for game in games for decision in game.decisions),
    }
    for name, expected in actual.items():
        if trailer[name] != expected:
            mismatches.append(f"trailer says {name} {trailer[name]}, the file holds {expected}")
    for name in ("games_crashed", "game_ms", "label_ms"):
        if trailer[name] < 0:
            mismatches.append(f"trailer {name} is negative ({trailer[name]})")

    return Reconciliation(path=str(path) if path is not None else None, width=width, vocab=vocab,
                          archetypes=archetype_names, tag=tag, games=games, trailer=trailer,
                          mismatches=mismatches)


def _read_decision(reader: _Reader, game_index: int) -> Decision:
    """一个决定：84 字节头（格式 4 的 13 个数加格式 5 的质量块 8 个 int）、状态行块、动作块，以及按头里字段决定的
    访问次数尾巴和往后模拟尾巴。质量块守恒在头里就核（写侧 C# 也核）：分账不齐的文件不是这个写法写出来的。"""
    step = reader.i32()
    seat = reader.i32()
    turn = reader.i32()
    kind = reader.i32()
    label = reader.i32()
    phase = reader.i32()
    value = reader.f32()
    hand = reader.i32()
    mine = reader.i32()
    theirs = reader.i32()
    counts = reader.i32()
    actions = reader.i32()
    rollouts = reader.i32()
    q_flags = struct.unpack("<I", reader.take(4))[0]
    q_attempts, q_completed, q_refused, q_voided, q_fault, q_dead, q_unindexed = reader.i32s(7)
    where = f"game {game_index}, decision {step}"
    if seat not in (1, 2):
        raise FormatError(f"{reader.path}: {where}: seat is {seat}, not 1 or 2")
    if kind not in (0, 1):
        raise FormatError(f"{reader.path}: {where}: kind is {kind}, not 0 (mulligan) or 1 (plain)")
    if min(hand, mine, theirs, counts, actions, rollouts) < 0:
        raise FormatError(f"{reader.path}: {where}: a head count is negative")
    if q_flags & ~Q_ALL:
        raise FormatError(f"{reader.path}: {where}: q_flags {q_flags} carries bits outside the known flag set")
    if min(q_attempts, q_completed, q_refused, q_voided, q_fault, q_dead, q_unindexed) < 0:
        raise FormatError(f"{reader.path}: {where}: a quality-block count is negative")
    if q_attempts != q_completed + q_refused + q_dead + q_voided:
        raise FormatError(f"{reader.path}: {where}: the quality block does not add up ({q_attempts} attempts,"
                          f" {q_completed} completed, {q_refused} refused, {q_dead} dead, {q_voided} voided)")
    rows = reader.i32()
    expected_rows = FIXED_ROWS + ACTIVATION_ROWS + hand + mine + theirs + counts
    if rows != expected_rows:
        raise FormatError(f"{reader.path}: {where}: the state block says {rows} rows and the head adds up to"
                          f" {expected_rows}")
    reader.skip(rows * STATE_ROW_BYTES)
    action_rows = reader.i32()
    if action_rows != actions:
        raise FormatError(f"{reader.path}: {where}: the head says {actions} action rows and the action block"
                          f" says {action_rows}")
    reader.skip(action_rows * ACTION_ROW_BYTES)
    visits = None
    if label == -2:
        visit_count = reader.i32()
        if visit_count < 0:
            raise FormatError(f"{reader.path}: {where}: negative visit count {visit_count}")
        visits = reader.i32s(visit_count)
    finish = threat = crash = unfinished = 0
    if rollouts > 0:
        finish, threat, crash, unfinished = reader.i32(), reader.i32(), reader.i32(), reader.i32()
        if min(finish, threat, crash, unfinished) < 0:
            raise FormatError(f"{reader.path}: {where}: a roll-forward outcome count is negative")
        if finish + threat + crash + unfinished > rollouts:
            raise FormatError(f"{reader.path}: {where}: the four labelled outcomes add up past the"
                              f" {rollouts} rollouts")
    return Decision(step=step, seat=seat, turn=turn, kind=kind, label=label, phase=phase, value=value,
                    hand=hand, mine=mine, theirs=theirs, counts=counts, actions=actions,
                    rollouts=rollouts, rows=rows, action_rows=action_rows, visits=visits,
                    finish=finish, threat=threat, crash=crash, unfinished=unfinished,
                    q_flags=q_flags, q_attempts=q_attempts, q_completed=q_completed, q_refused=q_refused,
                    q_voided=q_voided, q_fault=q_fault, q_dead=q_dead, q_unindexed=q_unindexed)


def readback(path: str | Path) -> Reconciliation:
    """读一份 .ls5 文件并返回对账结果；文件不存在抛 OSError，结构不对抛 FormatError。"""
    path = Path(path)
    return parse(path.read_bytes(), path)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Read back solostone-samples/5 (.ls5) sample files and reconcile their trailer counts.")
    parser.add_argument("paths", nargs="+", help=".ls5 sample files to read back")
    args = parser.parse_args(argv)
    status = 0
    for value in args.paths:
        try:
            result = readback(value)
        except FormatError as error:
            print(f"error: {error}", file=sys.stderr)
            status = max(status, 2)
            continue
        if result.ok:
            print(result.summary())
        else:
            for mismatch in result.mismatches:
                print(f"error: {value}: {mismatch}", file=sys.stderr)
            status = max(status, 1)
    return status


if __name__ == "__main__":
    raise SystemExit(main())
