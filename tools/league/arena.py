"""在同一版 LeagueSim 上交换两个模型的座位，按独立种子对判读。"""
from dataclasses import asdict
import hashlib
import json
import os
from pathlib import Path

from .arena_rules import Schedule, assess
from .matrix_runner import Records, Simulator


# 牌表代码的键与 Matrix 输出一致，依次为野猪术、暗牧、奇迹德、战士、圣骑士。
DECKS = ["e79e47d1e5e0", "3541723a397a", "75cf19e10073", "87cdd0e7d08a", "cdfa4a877bff"]


def fingerprints(args):
    result = {}
    for name in ("candidate", "champion", "dll"):
        with getattr(args, name).open("rb") as stream:
            result[name] = hashlib.file_digest(stream, "sha256").hexdigest()
    return result


def register(commands):
    configure(commands.add_parser("arena", help="paired cross-deck evaluation with swapped models"))
    replay = commands.add_parser("review", help="recompute an arena verdict from saved evidence")
    replay.add_argument("--run", type=Path, dest="review", required=True)
    replay.set_defaults(work=command)


def configure(parser):
    """注册同预算竞技场命令。"""
    for name in ("candidate", "champion", "out"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--dll", type=Path, default=Path(os.getenv("SOLOSTONE_BUILD_CACHE", "/cache/build-src"))
                        / "artifacts/bin/LeagueSim/release/LeagueSim.dll")
    parser.add_argument("--decks", nargs="+", default=DECKS, help="unique deck keys from --list")
    parser.add_argument("--seed", type=int, required=True)
    parser.add_argument("--games", type=int, default=20, help="even number of seeds per matchup")
    parser.add_argument("--sims", type=int, default=64, help="0 for neural, otherwise MCTS on both seats")
    parser.add_argument("--wave", type=int, default=8)
    parser.set_defaults(work=command)


def review(out: Path):
    """仅读取已有赛程和逐局证据，按当前判定规则复核，不覆盖原结果。"""
    plan = json.loads((out / "plan.json").read_text(encoding="utf-8"))
    schedule = Schedule(**plan["schedule"])
    return assess(schedule, Records(out, schedule.games, plan["sims"]))


def command(args):
    result = review(args.review) if getattr(args, "review", None) else run(args)
    print(json.dumps({k: v for k, v in result.items() if k != "matchups"}))
    return 0


def run(args):
    """执行计划，保存两边原始证据与判定，不覆盖已有目录。"""
    schedule = Schedule(tuple(args.decks), args.games, args.seed)
    if args.sims < 0 or args.wave < 1 or (args.sims and args.wave > args.sims):
        raise ValueError("invalid search budget")
    hashes = fingerprints(args)
    if hashes["candidate"] == hashes["champion"]:
        raise ValueError("identical model contents")
    args.out.mkdir(parents=True, exist_ok=False)
    plan = dict(schedule=asdict(schedule), sha256=hashes, sims=args.sims, wave=args.wave,
                candidate=args.candidate.name, champion=args.champion.name)
    (args.out / "plan.json").write_text(json.dumps(plan, indent=2), encoding="utf-8")
    evidence = Records(args.out, schedule.games, args.sims)
    result = assess(schedule, Simulator(evidence, args.candidate, args.champion, args.dll, args.wave))
    if hashes != fingerprints(args):
        raise ValueError("model or simulator changed during arena")
    (args.out / "result.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    return result
