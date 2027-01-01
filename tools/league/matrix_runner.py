"""LeagueSim 矩阵适配器，负责命令、逐局 TSV 与健康统计。"""
import csv
import io
import os
import re
import shutil
import stat
import subprocess
import tempfile
from dataclasses import dataclass
from pathlib import Path


def open_evidence(path: Path):
    """以二进制方式读取普通证据文件，拒绝符号链接、特殊文件和打开前被替换的文件。"""
    original = path.lstat()
    if not stat.S_ISREG(original.st_mode):
        raise ValueError(f"{path}: arena evidence is not a regular file")
    flags = os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0) | getattr(os, "O_NONBLOCK", 0) | getattr(os, "O_BINARY", 0)
    stream = os.fdopen(os.open(path, flags), "rb")
    opened = os.fstat(stream.fileno())
    if not stat.S_ISREG(opened.st_mode) or not os.path.samestat(original, opened):
        stream.close()
        raise ValueError(f"{path}: arena evidence changed before opening")
    return stream


def read_games(path, a, b, seed, games):
    """按赛程逐行取各局胜方（胜 1/2、平局 0、缺证 None）；缺陷进问题清单，不中断已排赛程。"""
    rows: list = [None] * games
    problems: list = []
    try:
        binary = open_evidence(path)
    except FileNotFoundError:
        problems.append(f"{path}: no matrix output")
        return rows, problems
    with binary, io.TextIOWrapper(binary, encoding="utf-8-sig", newline="") as stream:
        for i, row in enumerate(csv.DictReader(stream, delimiter="\t"), 1):
            slot = -1
            try:
                slot = int(row["seed"]) - seed
                if (row["key1"], row["key2"]) != (a, b) or row["first"] != str(slot % 2 + 1):
                    slot = -1
                finished, error, tied, winner = row["finished"], row["error"], row["tied"], row["winner"]
            except (KeyError, TypeError, ValueError):
                slot = -1
            if not 0 <= slot < games:
                problems.append(f"{path}: row {i} is not on the plan")
            elif rows[slot] is not None:
                problems.append(f"{path}: row {i} repeats game {slot + 1}")
            elif finished != "1" or error != "" or None in row:
                problems.append(f"{path}: row {i} did not finish cleanly")
            elif tied == "1" and winner == "0":
                rows[slot] = 0
            elif tied == "0" and winner in ("1", "2"):
                rows[slot] = int(winner)
            else:
                problems.append(f"{path}: row {i} has no usable winner")
    missing = [n + 1 for n, cell in enumerate(rows) if cell is None]
    if missing:
        problems.append(f"{path}: missing games {missing}")
    return rows, problems


def health(log, search):
    """完赛只说明得到终局。单独统计模拟作废与实际选牌回退。"""
    with open_evidence(log) as stream:
        lines = stream.read().decode("utf-8").splitlines()
    if "blank plays 0 on 0 cards without behaviour" not in lines:
        raise ValueError(f"{log}: missing clean blank-play summary")
    prefix = "mcts:" if search else "neural policy:"
    rows = [line for line in lines if line.lstrip().startswith(prefix)]
    if len(rows) != 1:
        raise ValueError(f"{log}: expected one {prefix} summary")
    pattern = r": (\d+) (?:searchable )?decisions, (\d+) fell back"
    if search:
        pattern += r".*void simulations (\d+).*internal faults (\d+)"
    match = re.search(pattern, rows[0])
    if not match:
        raise ValueError(f"{log}: unreadable policy summary")
    stats = dict(zip(["decisions", "fallbacks", "void", "faults"] if search else ["decisions", "fallbacks"],
                     map(int, match.groups())))
    if search:
        # 搜索的出口分账（格式 5 起汇总行带 attempts）：尝试数、死路、截断、非法值各按名字取；旧日志没有这些字段就不带。
        for key, field in (("refused_leaves", "refused leaves"), ("overflow", "overflow decisions"), ("attempts", "attempts"),
                           ("dead_ends", "dead ends"), ("truncated", "truncated"), ("illegal_values", "illegal values")):
            found = re.search(rf"{field} (\d+)", rows[0])
            if found:
                stats[key] = int(found[1])
    depths = [line.strip() for line in lines if line.strip().startswith("search depth:")]
    if search and depths:
        depth = re.fullmatch(r"search depth: (\d+) completed, (\d+) steps, max (\d+), turn\+1 (\d+), turn\+2 (\d+), turn\+4 (\d+)", depths[0])
        if len(depths) != 1 or not depth:
            raise ValueError(f"{log}: invalid search depth")
        completed, steps, longest, one, two, four = map(int, depth.groups())
        if not four <= two <= one <= completed or longest > steps:
            raise ValueError(f"{log}: inconsistent search depth")
        stats.update(completed=completed, steps=steps, max_steps=longest, turn1=one, turn2=two, turn4=four)
    return stats


@dataclass(frozen=True)
class Records:
    out: Path
    games: int
    sims: int

    def stem(self, seed, seat):
        return self.out / f"{seed}-candidate{seat}"

    def __call__(self, a, b, seed, seat):
        stem = self.stem(seed, seat)
        rows, problems = read_games(stem.with_suffix(".tsv"), a, b, seed, self.games)
        return rows, problems, health(stem.with_suffix(".log"), self.sims)

    def reuse_matchup(self, previous, a, b, seed) -> bool:
        """暂存同一对阵的两份矩阵和日志，通过赛程与健康摘要检查后才抄入新证据目录。"""
        with tempfile.TemporaryDirectory(dir=self.out, prefix=".resume-") as directory:
            staged = Records(Path(directory), self.games, self.sims)
            files = []
            try:
                for seat in (1, 2):
                    for suffix in (".tsv", ".log"):
                        src = previous.stem(seed, seat).with_suffix(suffix)
                        staged_file = staged.stem(seed, seat).with_suffix(suffix)
                        with open_evidence(src) as source, staged_file.open("xb") as target:
                            shutil.copyfileobj(source, target)
                        files.append(staged_file)
                    rows, problems, _ = staged(a, b, seed, seat)
                    if problems or None in rows:
                        return False
            except (OSError, ValueError, csv.Error):
                return False
            for file in files:
                with file.open("rb") as source, (self.out / file.name).open("xb") as target:
                    shutil.copyfileobj(source, target)
            return True


@dataclass(frozen=True)
class Simulator:
    records: Records
    candidate: Path
    champion: Path
    dll: Path
    wave: int

    def __call__(self, a, b, seed, seat):
        print(f"{a} vs {b} seed {seed} seat {seat}", flush=True)
        stem = self.records.stem(seed, seat)
        tsv = stem.with_suffix(".tsv")
        one, two = (self.candidate, self.champion) if seat == 1 else (self.champion, self.candidate)
        policy = "mcts" if self.records.sims else "neural"
        # 两副牌枚举 AA、AB、BB，仅取 AB。镜像只有一个对阵。
        cmd = ["dotnet", str(self.dll), "--matrix", f"{a},{b}", "--shard", "0/1" if a == b else "1/3",
               "--seed", str(seed), "--games", str(self.records.games), "--policy", policy, "--opponent-policy", policy,
               "--model", str(one), "--model2", str(two), "--out", str(tsv)]
        if self.records.sims:
            cmd.extend(["--mcts-simulations", str(self.records.sims), "--mcts-wave", str(self.wave)])
        env = dict(os.environ, SOLOSTONE_ROOT_NOISE="0", SOLOSTONE_PICK_TEMP="0", SOLOSTONE_GUMBEL="0")
        log = stem.with_suffix(".log")
        with log.open("x", encoding="utf-8") as stream:
            subprocess.run(cmd, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True)
        return self.records(a, b, seed, seat)
