"""本机的重放记录库: 把 Power.log 按局裁开存好、转成匿名的重放记录、编一份索引, 给训练校验挑局用。

日志只在负责人本机读; 日志和记录库都不入库。记录里只有数字、卡牌 ID、区域、时刻: 玩家名和账号在 replay_from_log.py
那一步就挡在记录外面了, 会话名用的也是客户端目录名里的时刻(目录名可能是人起的, 不带进来)。库里另存一份裁开的
对局日志(logs/): 每局只留 GameState 的行, 玩家名换成 Player1、Player2, 账号清零(见 split_games)。
客户端只留最近几个会话的 Power.log, 旧的自己滚掉(2026-12-13 看: 留 6 个会话, 12-10 试跑用的那批已经没了):
转出来的记录和裁开的日志是那些对局留下的唯一一份, 所以存在库里, 不放临时目录。

    python -I -B tools/league/replay_store.py update <记录库> [--logs <客户端的 Logs 目录>] [--force]
        扫描 Logs 目录下的会话(每个子目录里的 Power.log)。上次转过、日志没再变长的跳过; 其余的逐局裁开、转成记录,
        然后重写索引。客户端正在写的那个会话日志还在长, 下次 update 发现字节数变了会重转一遍。
        --logs 缺省时读库旁的 local.json(键 logs_dir, 本机路径不入库); 两处都没有才报错。
    python -I -B tools/league/replay_store.py add <记录库> <记录文件或目录> ...
        收进别处生成的记录(格式 solostone-replay/1, 文件名 game-<会话>-<第几局>.json): 日志已经滚掉、
        只剩记录的那些对局。
    python -I -B tools/league/replay_store.py index <记录库> [--replay-report <文件>] [--support <文件>]
        只重写索引(记录库里的记录都读一遍)。--replay-report 是模拟器 --replay-report 写的检查结果,
        并进每局条目的 replay 一栏, 原件在 checks/ 下留一份; --support 是模拟器 --cards 的回答
        (见下面 cards), 记在索引的 cards 一节。
    python -I -B tools/league/replay_store.py cards <记录库> [--support <文件>]
        库里出现过的卡牌 ID, 每行一个, 给模拟器的 --cards 用(卡在引擎里有没有行为, 要在引擎自己的进程里问:
        sim/league --cards 这个文件)。给了 --support 就按引擎的回答分组打印, 并记进索引。

记录库的布局:
    records/game-<会话>-<第几局>.json   一局一份, 格式 solostone-replay/1, 和 replay_from_log.py --out 写的相同
    logs/game-<会话>-<第几局>.log       这一局的 Power.log 裁开的那份: 只留 GameState 的行(别的记录器、任务清单的
                                        重复行都是噪音), 玩家名换成 Player1、Player2, 账号清零。只存成了记录的局
                                        (战棋不存)。记录就是从这份裁开的日志转出来的
    index.json                          每局一个条目(见 INDEX), 加汇总和 cards
    sessions.json                       每个会话: 日志多少字节、什么时候转的、多少局成了记录、跳过的局各是什么原因
    checks/replay-<时刻>.json           收到的重放检查结果, 原样留着

INDEX 里每局的条目:
  file, log, session, game, start, gametype, format    记录 source 里的那几样; log 是裁开的日志(logs/ 下)
  first_player, local_player, winner, local_won          座位和结果; 分不出胜负时 local_won 是 null
  players{"1": {hero, class, power}, "2": {...}}        英雄卡、英雄的职业(卡表的 cardClass; 皮肤英雄的职业和
                                                        基础英雄的相同)、开局的英雄技能
  steps, turns, skipped_lines                            步数、最后一个状态的全局回合数、日志里跳过的行数
  decisions{option, end_turn, hand_action, choice, mulligan_keep}
                                                        本地玩家的决定点: option 是发出的一次选项(打出、攻击、
                                                        用英雄技能……), end_turn 是结束回合, hand_action 是选项里没有
                                                        动作块的(交易这一类不出牌的动作), choice 是回答的一次一般
                                                        选择, mulligan_keep 是换牌留下的张数
  plays{"1": {卡牌 ID: 次数}, "2": {...}}                双方各从手牌打出过什么(攻击和英雄技能不算)
  cards                                                这一局里出现过的全部卡牌 ID(开局手牌、抽到、选到、打出的
                                                        来源和目标、战场、牌库底的牌、英雄和技能)
  cards_engine_lacks, cards_unasked                    问过引擎(--support)时才有: cards 里引擎没有的、没有行为的;
                                                        还没问过引擎的张数
  replay                                               有检查结果时才有: 整局对没对上、比了多少步、对上多少步、
                                                        第一处对不上在第几步第几回合、引擎没有的卡和没有行为的卡
"""
from __future__ import annotations

import argparse
import json
import re
import shutil
from shutil import copyfile
import sys
import tempfile
from collections import Counter
from datetime import datetime
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[2] / "tools"
sys.path.insert(0, str(TOOLS))

from league import replay_from_log as replay  # noqa: E402

STORE_FORMAT = "solostone-replay-store/1"
REPORT_FORMAT = "solostone-replay-report/1"
# 记录的文件名: 会话是客户端目录名里的时刻, 或者 log- 加路径的摘要(见 replay.session_name)。
RECORD_NAME = re.compile(r"game-(?P<session>\d{4}(?:_\d{2}){5}|log-[0-9a-f]{12})-(?P<game>\d{2,})\.json$")
# 一局不成记录的原因(_Game.skip_reason 的代号) → 打印时的人话。
REASONS = {
    "battlegrounds": "酒馆战棋",
    "not_two_players": "不是两个玩家",
    "player_numbers_not_1_and_2": "两个玩家的编号不是 1 和 2",
    "no_mulligan_for_both": "两个人没有各换过一次牌",
    "local_player_never_acted": "本地玩家一步都没动过",
}
CARD_TABLE = TOOLS.parent / "facts" / "league" / "source" / "cards.en.json"
# 日志里写着玩家名的几个位置: Entity=、Source=、Target=、Player=(实体号换成名字的写法), PlayerName=(DebugPrintGame),
# entityName=(方括号里, 玩家实体的那一个; 卡牌实体那里写的是卡名)。前面不能紧挨着字母, mainEntity= 这种不算。
KEY_AT = re.compile(r"(?<![A-Za-z_])(?:Entity|Source|Target|Player|PlayerName|entityName)=")
ACCOUNT = re.compile(r"GameAccountId=\[hi=\d+ lo=\d+\]")
# 两个玩家各叫过什么不在这里认: 读这一局的时候记下来(replay.PlayerNames), 换代号时给它(名字 → 玩家编号)。


def anonymise(line: str, seats: dict[str, int]) -> str:
    """一行的玩家名换成代号(Player 加玩家编号, 见 replay.PlayerNames), 账号清零。名字先在这几个位置上换: 那里的值
    以一个玩家名开头的才换, 卡名、别的字段原样。换完整行里还带着名字的(没想到的写法)一律换掉。"""
    out, at = [], 0
    for key in KEY_AT.finditer(line):
        rest = line[key.end():]
        for name in sorted(seats, key=len, reverse=True):
            for opener in ("", "["):
                if rest.startswith(opener + name):
                    out.append(line[at:key.end()] + opener + f"Player{seats[name]}")
                    at = key.end() + len(opener) + len(name)
                    break
            else:
                continue
            break
    out.append(line[at:])
    masked = "".join(out)
    for name, seat in seats.items():
        if name in masked:
            masked = masked.replace(name, f"Player{seat}")
    return ACCOUNT.sub("GameAccountId=[hi=0 lo=0]", masked)


def split_games(log: Path):
    """按局裁开一个会话的 Power.log, 逐局产出 (第几局, 这一局 GameState 的行); 战棋的局是 None。CREATE_GAME 之前
    的内容不属于任何一局。只留 GameState 的行: 重放记录生成器读的就是这些行, 别的记录器(Zone、Network……)和任务
    清单里的重复行是噪音。战棋的局(GameType=GT_BATTLEGROUNDS)一局几百个动作块, 引擎用不上, 不存也不转。"""
    index, lines, skip = 0, None, False
    with open(log, encoding="utf-8", errors="replace") as handle:
        for raw in handle:
            if "GameState." not in raw:
                continue
            if "DebugPrintPower() - CREATE_GAME" in raw:
                if lines is not None:
                    yield index, None if skip else lines
                index, lines, skip = index + 1, [], False
            if lines is None or skip:
                continue
            if "GameType=GT_BATTLEGROUNDS" in raw:
                skip, lines = True, []
                continue
            lines.append(raw.rstrip("\r\n"))
    if lines is not None:
        yield index, None if skip else lines
README = """# 本机的对局记录库(不入库)

这里的记录是用本机的 Power.log 转出来的匿名重放记录, 给训练校验挑局用。日志和这个目录都不进 git。
records/ 是记录, logs/ 是每局裁开的日志(只留 GameState 的行, 玩家名换成 Player1、Player2, 账号清零)。
布局和每局的条目见 tools/league/replay_store.py 开头的说明。更新和检查:

    python -I -B tools/league/replay_store.py update <这个目录> --logs <客户端的 Logs 目录>
    dotnet run -c Release --project sim/league/LeagueSim.csproj -- --replay-dir <这个目录>/records --replay-report <临时文件>
    python -I -B tools/league/replay_store.py index <这个目录> --replay-report <临时文件>
"""
_classes: dict[str, str] | None = None


def now() -> str:
    return datetime.now().strftime("%Y-%m-%dT%H:%M:%S")


def load_json(path: Path, default):
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return default


def dump_json(path: Path, value) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=1), encoding="utf-8")


def card_class(card_id: str | None) -> str | None:
    """英雄的职业: 卡表里的 cardClass。表里没有的卡(新出的、表没更新)是 None。"""
    global _classes
    if card_id is None:
        return None
    if _classes is None:
        table = load_json(CARD_TABLE, {})
        rows = table.values() if isinstance(table, dict) else table
        _classes = {row.get("id"): row.get("cardClass") for row in rows if isinstance(row, dict)}
    return _classes.get(card_id)


def cards_of(record: dict) -> set[str]:
    """一局记录里出现过的全部卡牌 ID。区域、类型、draws 的第三项(bottom、deck)这些不是卡牌 ID 的字符串不取。"""
    ids: set[str] = set()
    add = ids.add

    def draw(card) -> None:
        if isinstance(card, list) and len(card) > 1 and isinstance(card[1], str):
            add(card[1])

    def view(state) -> None:
        for player in (state or {}).values():
            if not isinstance(player, dict):
                continue
            for card in player.get("hand") or []:
                if isinstance(card, str):
                    add(card)
            for minion in player.get("board") or []:
                add((minion or {}).get("card"))
            for part in ("hero", "power", "weapon"):
                add((player.get(part) or {}).get("card"))

    for mulligan in record.get("mulligan", {}).values():
        for card in mulligan.get("opening") or []:
            add(card)
        for card in mulligan.get("keep") or []:
            add(card)
        for card in mulligan.get("draws") or []:
            draw(card)
    for player in record.get("players", {}).values():
        add(player.get("hero"))
        add(player.get("power"))
    view(record.get("final"))
    for step in record.get("steps", []):
        view(step.get("state"))
        for ref in (step.get("source"), step.get("target")):
            add((ref or {}).get("card"))
        for card in step.get("pick") or []:
            add(card)
        for card in step.get("draws") or []:
            draw(card)
        for cards in (step.get("deck_bottom") or {}).values():
            for card in cards or []:
                add(card)
        for entry in step.get("legal") or []:
            if len(entry) > 1:
                add(entry[1])
    return {card for card in ids if isinstance(card, str) and card}


def entry_of(name: str, record: dict, log: str | None = None) -> dict:
    """索引里的一局。log 是裁开的日志在库里的相对路径(收进来的记录没有, 是 None)。"""
    source, local = record["source"], record["local_player"]
    steps = record["steps"]
    plays: dict[str, Counter] = {}
    decisions: Counter = Counter()
    for step in steps:
        card = (step.get("source") or {}).get("card")
        if step.get("block") == "PLAY" and (step.get("source") or {}).get("zone") == "HAND" and card:
            plays.setdefault(str(step["actor"]), Counter())[card] += 1
        if step["actor"] != local:
            continue
        if step["kind"] == "choice":
            decisions["choice"] += 1
        elif step["kind"] == "end_turn":
            decisions["end_turn"] += 1
        elif step["kind"] == "option":
            decisions["hand_action" if step.get("block") is None else "option"] += 1
    winner = (record.get("result") or {}).get("winner", 0)
    mulligan = record.get("mulligan", {}).get(str(local), {})
    return {
        "file": name, "log": log,
        "session": source["session"], "game": source["game"], "start": source.get("start"),
        "gametype": source.get("gametype"), "format": source.get("format"),
        "first_player": record.get("first_player"), "local_player": local, "winner": winner,
        "local_won": None if not winner else winner == local,
        "players": {number: {"hero": player.get("hero"), "class": card_class(player.get("hero")),
                             "power": player.get("power")}
                    for number, player in record.get("players", {}).items()},
        "steps": len(steps), "turns": (record.get("final") or {}).get("turn"),
        "skipped_lines": record.get("skipped_lines"),
        "decisions": {"option": decisions["option"], "end_turn": decisions["end_turn"],
                      "hand_action": decisions["hand_action"], "choice": decisions["choice"],
                      "mulligan_keep": len(mulligan.get("keep", []))},
        "plays": {number: dict(sorted(counter.items())) for number, counter in sorted(plays.items())},
        "cards": sorted(cards_of(record)),
    }


def replay_of(item: dict) -> dict:
    """模拟器 --replay-report 里的一条 → 索引这一局的 replay 一栏。步数换成从 1 数的(报告里从 0 数)。"""
    first = item.get("firstMismatchStep")
    return {
        "stage": item.get("stage"), "fully_matched": bool(item.get("fullyMatched")),
        "steps_compared": item.get("stepsCompared"), "steps_matched": item.get("stepsMatched"),
        "first_mismatch_step": None if not isinstance(first, int) or first < 0 else first + 1,
        "first_mismatch_turn": item.get("firstMismatchTurn"),
        "details": list(item.get("details") or [])[:20],
        "missing_cards": list(item.get("missingCards") or []),
        "blank_cards": list(item.get("blankCards") or []),
        "notes": len(item.get("notes") or []), "retries": len(item.get("retries") or []),
        "legal_findings": len(item.get("legalFindings") or []), "winner": item.get("winnerLine"),
    }


def read_support(path: Path) -> dict[str, str]:
    """模拟器 --cards 的回答: 每行 卡牌 ID、制表符、implemented / no-behaviour / missing。"""
    support = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        parts = line.split("\t")
        if len(parts) >= 2:
            support[parts[0]] = parts[1]
    return support


def find_sessions(logs_root: Path) -> list[tuple[str, Path]]:
    """Logs 目录下的会话: 每个子目录里的 Power.log。名字用 replay.session_name 的, 目录名本身不带出去。"""
    found = []
    for folder in sorted(logs_root.iterdir(), key=lambda item: item.name):
        log = folder / "Power.log"
        if log.is_file():
            found.append((replay.session_name(log), log))
    return sorted(found)


class Store:
    def __init__(self, root: Path):
        self.root = root
        self.records = root / "records"
        self.logs = root / "logs"
        self.sessions_path = root / "sessions.json"
        self.index_path = root / "index.json"
        self.checks = root / "checks"

    def sessions(self) -> dict:
        return load_json(self.sessions_path, {})

    def save_sessions(self, sessions: dict) -> None:
        dump_json(self.sessions_path, sessions)

    def convert(self, session: str, log: Path) -> dict:
        """一个会话的 Power.log 逐局裁开、转成记录。记录和裁开的日志出自同一次读取, 所以两样一定对得上: 每一局
        原始的行写进临时目录读一遍(玩家各叫过什么也是这一遍里记下来的, 见 replay.PlayerNames), 进库的那份已经
        换过代号, 带名字的只在本机的临时目录里待到这一局读完。先删这个会话旧的记录和日志: 日志变长了, 局数和
        内容都会变。"""
        self.logs.mkdir(parents=True, exist_ok=True)
        for old in self.records.glob(f"game-{session}-*.json"):
            old.unlink()
        for old in self.logs.glob(f"game-{session}-*.log"):
            old.unlink()
        reasons: Counter = Counter()
        games = kept = 0
        with tempfile.TemporaryDirectory() as scratch:
            raw = Path(scratch) / "game.log"
            for index, lines in split_games(log):
                games += 1
                if lines is None:
                    reasons["battlegrounds"] += 1
                    continue
                raw.write_text("".join(line + "\n" for line in lines), encoding="utf-8")
                names = replay.PlayerNames()
                (parser, skipped), = replay.read_log(raw, names.attach)
                record, reason = replay.build_game(parser, skipped, session, index)
                if record is None:
                    reasons[reason] += 1
                    continue
                dump_json(self.records / f"game-{session}-{index:02d}.json", record)
                (self.logs / f"game-{session}-{index:02d}.log").write_text(
                    "".join(anonymise(line, names.seats()) + "\n" for line in lines), encoding="utf-8")
                kept += 1
        return {"log_bytes": log.stat().st_size, "converted": now(), "games": games,
                "records": kept, "skipped": dict(sorted(reasons.items()))}

    def update(self, logs_root: Path, force: bool = False) -> list[str]:
        # 原始 Power.log 全部归档(raw-logs/, 2026-12-14 负责人的规则: 本地所有游戏日志都要保存, 作训练素材)。
        # 客户端只留六个会话, 不归档的轮转就没了。已归档且没变化的跳过。
        raws = self.root / "raw-logs"
        raws.mkdir(parents=True, exist_ok=True)
        for session, log in find_sessions(logs_root):
            archive = raws / f"{session}-Power.log"
            size = log.stat().st_size
            if not (archive.exists() and archive.stat().st_size == size):
                copyfile(log, archive)
        sessions = self.sessions()
        lines = []
        for session, log in find_sessions(logs_root):
            size = log.stat().st_size
            state = sessions.get(session)
            if not force and state and not state.get("imported") and state.get("log_bytes") == size:
                lines.append(f"{session}: unchanged ({state.get('records', 0)} record(s))")
                continue
            sessions[session] = state = self.convert(session, log)
            skipped = ", ".join(f"{REASONS.get(reason, reason)} {count}" for reason, count in state["skipped"].items())
            lines.append(f"{session}: {state['records']} record(s), {state['games'] - state['records']} game(s) skipped"
                         + (f" ({skipped})" if skipped else ""))
        self.save_sessions(sessions)
        return lines

    def add(self, paths: list[Path]) -> list[str]:
        """收进别处生成的记录; 文件名不合规范、或者不是这个格式的记录不动(名字可能是人起的, 不打印)。"""
        sessions = self.sessions()
        added, left = 0, 0
        for path in paths:
            files = sorted(path.glob("*.json")) if path.is_dir() else [path]
            for file in files:
                match = RECORD_NAME.fullmatch(file.name) if file.is_file() else None
                record = load_json(file, None) if match else None
                if not match or not isinstance(record, dict) or record.get("format") != replay.RECORD_FORMAT:
                    left += 1
                    continue
                shutil.copyfile(file, self.records / file.name)
                sessions.setdefault(match["session"], {})["imported"] = True
                added += 1
        for session, state in sessions.items():
            if state.get("imported"):
                state["records"] = sum(1 for _ in self.records.glob(f"game-{session}-*.json"))
        self.save_sessions(sessions)
        lines = [f"added {added} record(s)"
                 + (f", left out {left} file(s) that are not a record named game-<session>-<n>.json" if left else "")]
        lines += [f"{session}: imported, {state.get('records', 0)} record(s) (the log is gone; it cannot be converted again)"
                  for session, state in sorted(sessions.items()) if state.get("imported")]
        return lines

    def build_index(self, report: dict | None = None, support: dict[str, str] | None = None) -> dict:
        """重写 index.json。上一次的 replay 一栏和引擎的回答留着(记录没变, 结果就还有效), 新给的盖上去。"""
        previous = load_json(self.index_path, {})
        old = {entry.get("file"): entry for entry in previous.get("entries", []) if isinstance(entry, dict)}
        engine = dict(previous.get("cards", {}).get("engine", {}))
        if support is not None:
            engine = support
        checked = {item.get("file"): item for item in (report or {}).get("records", [])}
        entries, local_classes = [], Counter()
        for file in sorted(self.records.glob("*.json")):
            record = load_json(file, None)
            if not isinstance(record, dict) or record.get("format") != replay.RECORD_FORMAT:
                continue
            trimmed = self.logs / (file.name[:-5] + ".log")
            entry = entry_of(file.name, record, f"logs/{trimmed.name}" if trimmed.is_file() else None)
            if old.get(file.name, {}).get("replay"):
                entry["replay"] = old[file.name]["replay"]
            if file.name in checked:
                entry["replay"] = replay_of(checked[file.name])
            if engine:
                entry["cards_engine_lacks"] = [card for card in entry["cards"] if engine.get(card) in ("missing", "no-behaviour")]
                entry["cards_unasked"] = sum(1 for card in entry["cards"] if card not in engine)
            local = entry["players"].get(str(entry["local_player"]), {})
            if local.get("class"):
                local_classes[local["class"]] += 1
            entries.append(entry)
        replays = [entry["replay"] for entry in entries if "replay" in entry]
        index = {
            "format": STORE_FORMAT, "generated": now(), "games": len(entries),
            "local_classes": dict(sorted(local_classes.items())),
            "replay": {"checked": len(replays), "fully_matched": sum(1 for r in replays if r["fully_matched"]),
                       "steps": sum(entry["steps"] for entry in entries if "replay" in entry),
                       "steps_compared": sum(r["steps_compared"] or 0 for r in replays)},
            "cards": {"asked": len(engine), "implemented": sum(1 for status in engine.values() if status == "implemented"),
                      "no_behaviour": sum(1 for status in engine.values() if status == "no-behaviour"),
                      "missing": sum(1 for status in engine.values() if status == "missing"),
                      "engine": dict(sorted(engine.items()))},
            "entries": entries,
        }
        dump_json(self.index_path, index)
        return index

    def card_ids(self) -> list[str]:
        ids: set[str] = set()
        for file in sorted(self.records.glob("*.json")):
            record = load_json(file, None)
            if isinstance(record, dict) and record.get("format") == replay.RECORD_FORMAT:
                ids |= cards_of(record)
        return sorted(ids)


def take_report(store: Store, path: Path) -> dict:
    """读模拟器写的检查结果, 原件在 checks/ 下留一份。"""
    report = load_json(path, {})
    if not isinstance(report, dict) or report.get("format") != REPORT_FORMAT or not isinstance(report.get("records"), list):
        raise SystemExit(f"not a {REPORT_FORMAT} report: the simulator writes it with --replay-report")
    store.checks.mkdir(parents=True, exist_ok=True)
    stamp = re.sub(r"[^0-9A-Za-z_-]", "-", str(report.get("generated") or "report"))
    kept = store.checks / f"replay-{stamp}.json"
    if path.resolve() != kept.resolve():
        shutil.copyfile(path, kept)
    return report


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="本机的重放记录库: 存匿名的重放记录, 编索引(日志和记录都不入库)")
    commands = ap.add_subparsers(dest="command", required=True)
    update = commands.add_parser("update", help="把 Logs 目录下的会话转成记录, 重写索引")
    update.add_argument("store", type=Path)
    update.add_argument("--logs", type=Path, help="客户端的 Logs 目录(每个会话一个子目录); 缺省读库旁 local.json 的 logs_dir")
    update.add_argument("--force", action="store_true", help="日志没变的也重转")
    add = commands.add_parser("add", help="收进别处生成的记录")
    add.add_argument("store", type=Path)
    add.add_argument("paths", nargs="+", type=Path)
    index = commands.add_parser("index", help="只重写索引")
    index.add_argument("store", type=Path)
    index.add_argument("--replay-report", type=Path, help="模拟器 --replay-report 写的文件")
    index.add_argument("--support", type=Path, help="模拟器 --cards 写的回答")
    cards = commands.add_parser("cards", help="库里出现过的卡牌 ID, 每行一个")
    cards.add_argument("store", type=Path)
    cards.add_argument("--support", type=Path, help="模拟器 --cards 写的回答: 按它分组打印, 并记进索引")
    args = ap.parse_args(argv)

    store = Store(args.store)
    store.root.mkdir(parents=True, exist_ok=True)
    store.records.mkdir(parents=True, exist_ok=True)
    store.logs.mkdir(parents=True, exist_ok=True)
    summary = None
    if args.command == "update":
        if args.logs is None:
            local = store.root / "local.json"
            if local.is_file():
                args.logs = Path(json.loads(local.read_text(encoding="utf-8"))["logs_dir"])
        if args.logs is None:
            raise SystemExit('no Logs directory: pass --logs, or write {"logs_dir": "..."} into <库>/local.json (库里, 不入库)')
        if not args.logs.is_dir():
            raise SystemExit("the Logs directory was not found")
        print("\n".join(store.update(args.logs, args.force)))
        summary = store.build_index()
    elif args.command == "add":
        print("\n".join(store.add(args.paths)))
        summary = store.build_index()
    elif args.command == "index":
        support = read_support(args.support) if args.support else None
        report = take_report(store, args.replay_report) if args.replay_report else None
        summary = store.build_index(report, support)
    else:
        ids = store.card_ids()
        if args.support:
            support = read_support(args.support)
            for status in ("implemented", "no-behaviour", "missing"):
                print(f"# {status}")
                print("\n".join(card for card in ids if support.get(card) == status))
            print("# not asked")
            print("\n".join(card for card in ids if card not in support))
            summary = store.build_index(support=support)
        else:
            print("\n".join(ids))
    if summary is not None:
        store.root.joinpath("README.md").write_text(README, encoding="utf-8")
        replayed = summary["replay"]
        print(f"index: {summary['games']} game(s); replay checked {replayed['checked']}, fully matched"
            f" {replayed['fully_matched']}, {replayed['steps_compared']} of {replayed['steps']} steps compared")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
