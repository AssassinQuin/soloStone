#!/usr/bin/env python
"""K5 战术题库：记录格式、校验与隔离、候选池采集、牌表家族标注、报告器。给下一位实现者的交接单在 docs/training-loop/K5-BANK.md。

整局输赢掺着后面的抽牌，回答不了「当时能不能斩杀」。题库把一个战术局面钉在重放记录的某一步上，目标由引擎判定，
只做评估，不给自博弈当标准动作。局面地址沿用模拟器已有的约定：记录文件 + 步号 + 行动方，换牌是步号 -1
（ReplayDecision.StepIndex 同一条）。完整内部状态不进题库，重演时由 ReplayPlayer 重建。

    python -I -B tools/league/tactical_bank.py validate <题库.json> [--allow-missing-archetypes]
    python -I -B tools/league/tactical_bank.py collect <记录库目录> --out <候选清单.json> [--partial]
    python -I -B tools/league/tactical_bank.py annotate-family <题库或候选清单.json> [--records <记录目录>] [--meta <环境统计>] [--out <输出.json>] [--require-all]
    python -I -B tools/league/tactical_bank.py report <题库.json> <结果.json> [--out <报告.json>]

三种文件都按严格 JSON 读写：NaN/Infinity、重复键、未知键一律拒收。
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from collections import Counter, defaultdict
from pathlib import Path

BANK_FORMAT = "solostone-tactical-bank/1"
CANDIDATES_FORMAT = "solostone-tactical-candidates/1"
RESULTS_FORMAT = "solostone-tactical-results/1"
REPORT_FORMAT = "solostone-tactical-report/1"
RECORD_FORMAT = "solostone-replay/1"
STORE_FORMAT = "solostone-replay-store/1"

ARCHETYPES = ("aggro", "midrange", "control", "otk")
POLARITIES = ("positive", "negative")
SPLITS = ("dev", "blind")
METHODS = ("model", "search")
POSITION_KINDS = ("replay-record", "engine-record", "synthetic")
# 目标种类：即时斩杀、交换后保住场攻、留解牌、必须立即解场（跨回合防反杀）、OTK 启动与保件、换牌。
GOAL_KINDS = ("lethal", "survive", "hold", "defend", "otk", "mulligan")
# 重放记录里每一步都是它行动方的一次决定：本地玩家的 option/choice/end_turn，对手的顶层 block。
DECISION_KINDS = ("option", "end_turn", "choice", "block")


class BankError(ValueError):
    """题库、候选清单或结果文件不合格式或违反隔离规则；消息逐条列出，一次报全。"""

    def __init__(self, errors):
        self.errors = list(errors)
        super().__init__("; ".join(self.errors) if self.errors else "invalid")


# ---- 严格 JSON 与规格核对 -------------------------------------------------------------------------

def _no_constant(name):
    raise ValueError(f"non-finite number {name} is not allowed")


def _no_duplicate_keys(pairs):
    out = {}
    for key, value in pairs:
        if key in out:
            raise ValueError(f"duplicate key {key!r}")
        out[key] = value
    return out


def load_json(path):
    """严格读一份 JSON：NaN/Infinity 与重复键都拒，错误带文件名。"""
    path = Path(path)
    try:
        with open(path, encoding="utf-8") as handle:
            return json.loads(handle.read(), parse_constant=_no_constant, object_pairs_hook=_no_duplicate_keys)
    except ValueError as error:
        raise BankError([f"{path.name}: {error}"]) from None


def dump_json(obj, path):
    """写出时同样不许 NaN，换行固定 LF，方便比对。"""
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(obj, handle, ensure_ascii=False, indent=1, allow_nan=False)
        handle.write("\n")


ANY = "any"
NUM = "num"


def _type_name(value):
    if value is None:
        return "null"
    if isinstance(value, bool):
        return "bool"
    if isinstance(value, int):
        return "int"
    if isinstance(value, float):
        return "float"
    if isinstance(value, str):
        return "str"
    if isinstance(value, list):
        return "list"
    if isinstance(value, dict):
        return "object"
    return type(value).__name__


def _describe(spec):
    if isinstance(spec, tuple):
        return " or ".join(_describe(part) for part in spec)
    if isinstance(spec, frozenset):
        return "|".join(sorted(spec))
    if isinstance(spec, list):
        return f"list of {_describe(spec[0])}"
    if isinstance(spec, dict):
        return "object"
    return spec


def _check(value, spec, where, errors):
    """按规格核对一个值。规格：基本类型名字串、若干候选的元组、字串枚举的 frozenset、列表规格的一元列表、
    键精确的对象字典；"object" 是任意键的对象，"any" 不查。不符的都收进 errors，不遇错即停。"""
    if isinstance(spec, tuple):
        for alt in spec:
            probe = []
            _check(value, alt, where, probe)
            if not probe:
                return
        errors.append(f"{where}: expected {_describe(spec)}, got {_type_name(value)}")
    elif isinstance(spec, frozenset):
        if value not in spec:
            errors.append(f"{where}: {value!r} is not one of {_describe(spec)}")
    elif spec == ANY:
        pass
    elif spec == NUM:
        if isinstance(value, bool) or not isinstance(value, (int, float)):
            errors.append(f"{where}: expected a number, got {_type_name(value)}")
    elif spec == "object":
        if not isinstance(value, dict):
            errors.append(f"{where}: expected object, got {_type_name(value)}")
    elif isinstance(spec, str):
        if _type_name(value) != spec:
            errors.append(f"{where}: expected {spec}, got {_type_name(value)}")
    elif isinstance(spec, list):
        if not isinstance(value, list):
            errors.append(f"{where}: expected {_describe(spec)}, got {_type_name(value)}")
        else:
            for i, item in enumerate(value):
                _check(item, spec[0], f"{where}[{i}]", errors)
    else:
        if not isinstance(value, dict):
            errors.append(f"{where}: expected object, got {_type_name(value)}")
            return
        for key in value:
            if key not in spec:
                errors.append(f"{where}: unknown key {key!r}")
        for key, sub in spec.items():
            if key not in value:
                errors.append(f"{where}: missing key {key!r}")
            else:
                _check(value[key], sub, f"{where}.{key}", errors)


def _fail(errors):
    if errors:
        raise BankError(errors)


# ---- 题库格式 -------------------------------------------------------------------------------------

SEAT_VERSION = {"1": ("str", "null"), "2": ("str", "null")}
CHANGE = {"field": "str", "from": ANY, "to": ANY}
POSITION = {
    "kind": frozenset(POSITION_KINDS),
    "file": ("str", "null"),
    "step": ("int", "null"),
    "seat": "int",
    "builder": ("str", "null"),
    "params": "object",
}
GOAL = {"kind": frozenset(GOAL_KINDS), "judge": "str", "params": "object"}
RECORD = {
    "id": "str",
    "archetype": frozenset(ARCHETYPES),
    "polarity": frozenset(POLARITIES),
    "position": POSITION,
    "rules_version": "str",
    "deck_version": SEAT_VERSION,
    "deck_family": {"1": "str", "2": "str"},
    "seed": "int",
    "legal": (["str"], "null"),
    "time_budget_ms": "int",
    "goal": GOAL,
    "pair": ("str", "null"),
    "changes": [CHANGE],
    "solutions": [["str"]],
    "stochastic": ({"seeds": "int", "hits": "int"}, "null"),
    "isolation": {"split": frozenset(SPLITS), "variant_of": ("str", "null"), "reviewed_failures": "int"},
}
BANK = {"format": "str", "records": [RECORD]}


def load_bank(path):
    bank = load_json(path)
    errors = validate_bank(bank, require_all=False)
    _fail(errors)
    return bank


def _game_key(record):
    """来源局：有记录文件的按文件；规则复现的按构造器。隔离检查按这个键分组。"""
    position = record["position"]
    return position["file"] if position["file"] is not None else f"synthetic:{position['builder']}"


def _variant_root(record, by_id, errors):
    """沿 variant_of 走到头；成环报错并以自己为根。"""
    seen = set()
    rid = record["id"]
    while rid in by_id and by_id[rid]["isolation"]["variant_of"] is not None:
        if rid in seen:
            errors.append(f"{rid}: variant_of forms a cycle")
            return record["id"]
        seen.add(rid)
        rid = by_id[rid]["isolation"]["variant_of"]
    return rid


def _validate_record(record, index):
    errors = []
    where = f"records[{index}]"
    position = record["position"]
    if position["seat"] not in (1, 2):
        errors.append(f"{where}.position.seat: {position['seat']} is not 1 or 2")
    if position["step"] is not None and position["step"] < -1:
        errors.append(f"{where}.position.step: {position['step']} is below -1 (mulligan is -1)")
    if position["kind"] == "synthetic":
        if position["builder"] is None:
            errors.append(f"{where}.position.builder: a synthetic position names the engine-side builder")
        if position["file"] is not None or position["step"] is not None:
            errors.append(f"{where}.position: a synthetic position has no file or step")
    else:
        if position["file"] is None or position["step"] is None:
            errors.append(f"{where}.position: a {position['kind']} position needs file and step")
        if position["builder"] is not None or position["params"]:
            errors.append(f"{where}.position: builder and params belong to a synthetic position")
    if record["time_budget_ms"] <= 0:
        errors.append(f"{where}.time_budget_ms: must be positive")
    if record["polarity"] == "negative":
        if len(record["changes"]) != 1:
            errors.append(f"{where}.changes: a negative changes exactly one condition of its positive, got {len(record['changes'])}")
        if record["solutions"]:
            errors.append(f"{where}.solutions: a negative has no solutions")
        if record["pair"] is None:
            errors.append(f"{where}.pair: a negative names the positive it is derived from")
    else:
        if record["changes"]:
            errors.append(f"{where}.changes: only a negative carries changes")
        if not record["solutions"]:
            errors.append(f"{where}.solutions: a positive declares at least one solution")
    if record["stochastic"] is not None:
        seeds, hits = record["stochastic"]["seeds"], record["stochastic"]["hits"]
        if seeds < 1:
            errors.append(f"{where}.stochastic.seeds: at least one seed")
        if not 0 <= hits <= seeds:
            errors.append(f"{where}.stochastic.hits: {hits} is not within 0..{seeds}")
    isolation = record["isolation"]
    if isolation["reviewed_failures"] < 0:
        errors.append(f"{where}.isolation.reviewed_failures: negative count")
    if isolation["split"] == "blind" and isolation["reviewed_failures"] > 0:
        errors.append(f"{where}.isolation: a position whose failures were reviewed repeatedly stays in dev")
    return errors


def _validate_pairs(records, by_id, require_all):
    errors = []
    paired = Counter()
    for i, record in enumerate(records):
        if record["polarity"] != "negative":
            continue
        where = f"records[{i}]"
        positive = by_id.get(record["pair"])
        if positive is None:
            errors.append(f"{where}.pair: {record['pair']!r} is not in the bank")
            continue
        if positive["polarity"] != "positive":
            errors.append(f"{where}.pair: {record['pair']!r} is not a positive")
            continue
        if positive["archetype"] != record["archetype"]:
            errors.append(f"{where}.archetype: differs from its positive {record['pair']!r}")
        if _level(positive) != _level(record):
            errors.append(f"{where}.id: a pair stays in one level")
        if positive["seed"] != record["seed"]:
            errors.append(f"{where}.seed: a pair needs the same seed")
        for key in ("kind", "file", "step", "seat", "builder", "params"):
            if positive["position"][key] != record["position"][key]:
                errors.append(f"{where}.position.{key}: a negative sits on its positive's position; only the changed condition differs")
        if positive["isolation"]["split"] != record["isolation"]["split"]:
            errors.append(f"{where}.isolation.split: a pair stays in one split")
        paired[record["archetype"]] += 1
    for i, record in enumerate(records):
        if record["polarity"] == "positive" and record["pair"] is not None:
            other = by_id.get(record["pair"])
            if other is None or other["polarity"] != "negative" or other["pair"] != record["id"]:
                errors.append(f"records[{i}].pair: {record['pair']!r} does not point back at this positive")
    present = {record["archetype"] for record in records}
    for archetype in sorted(present):
        if paired[archetype] == 0:
            errors.append(f"archetype {archetype}: no positive/negative pair")
    if require_all:
        for archetype in ARCHETYPES:
            if archetype not in present:
                errors.append(f"archetype {archetype}: missing (the first batch needs all four)")
    return errors


def _validate_isolation(records, by_id):
    """开发集与盲测集按来源局、牌表家族、衍生变体三把钥匙隔离；同一把钥匙落在两个集合就报错。"""
    errors = []
    games, families, roots = {}, {}, {}
    for record in records:
        rid, split = record["id"], record["isolation"]["split"]
        game = _game_key(record)
        if game in games and games[game] != split:
            errors.append(f"{rid}: source game {game} is already in {games[game]}, cannot also be in {split}")
        games.setdefault(game, split)
        for seat, family in record["deck_family"].items():
            if family in families and families[family] != split:
                errors.append(f"{rid}: deck family {family} (seat {seat}) is already in {families[family]}, cannot also be in {split}")
            families.setdefault(family, split)
        root = _variant_root(record, by_id, errors)
        if root in roots and roots[root] != split:
            errors.append(f"{rid}: variant family of {root} is already in {roots[root]}, cannot also be in {split}")
        roots.setdefault(root, split)
    return errors


def validate_bank(bank, require_all=True):
    """返回全部不符合之处；空列表即通过。require_all 要求四类各有正反例，边建边验时可以关掉。"""
    errors = []
    _check(bank, BANK, "bank", errors)
    if errors:
        return errors
    if bank["format"] != BANK_FORMAT:
        return [f"bank.format: expected {BANK_FORMAT!r}, got {bank['format']!r}"]
    by_id = {}
    for i, record in enumerate(bank["records"]):
        errors += _validate_record(record, i)
        if record["id"] in by_id:
            errors.append(f"records[{i}].id: duplicate id {record['id']!r}")
        by_id.setdefault(record["id"], record)
    if errors:
        return errors
    errors += _validate_pairs(bank["records"], by_id, require_all)
    errors += _validate_isolation(bank["records"], by_id)
    return errors


# ---- 候选池：真实对局进题库的入口 ------------------------------------------------------------------

ACTION = {
    "source": ("str", "null"), "source_zone": ("str", "null"), "source_pos": ("int", "null"),
    "target": ("str", "null"), "target_pos": ("int", "null"),
    # pick 和 keep 里对手没揭晓的牌是 null（和记录格式一致）。
    "position": ("int", "null"), "pick": ([("str", "null")], "null"), "choice": ("str", "null"), "keep": ([("str", "null")], "null"),
}
CANDIDATE = {
    "file": "str", "session": "str", "game": "int", "step": "int", "turn": "int",
    "seat": "int", "phase": frozenset(("mulligan", "action")),
    "kind": "str", "block": ("str", "null"), "action": ACTION,
    "deck_version": SEAT_VERSION, "deck_family": SEAT_VERSION,
    "seed": "int", "aligned": "bool",
}
GAME = {
    "file": "str", "session": "str", "game": "int", "local_player": "int",
    "winner": ("int", "null"), "local_won": ("bool", "null"),
    "classes": {"1": ("str", "null"), "2": ("str", "null")},
    "steps": "int", "status": frozenset(("aligned", "partial", "unchecked")), "first_mismatch_step": ("int", "null"),
    "candidates": {"1": "int", "2": "int"},
}
CANDIDATES = {
    "format": "str", "store_format": "str", "partial": "bool",
    "games": [GAME], "candidates": [CANDIDATE], "summary": "object",
}


def group_seed(session, game):
    """和 ReplaySamples.GroupSeed 同一条算式，题库和样本文件才报同一个种子：引擎自己写的记录（会话名 solostone
    或空）直接用局号；日志写的记录是会话名的 FNV-1a 再异或局号，字节序固定，跨进程稳定。"""
    if not session or session == "solostone":
        return game
    h = 2166136261
    for byte in session.encode("utf-8"):
        h = ((h ^ byte) * 16777619) & 0xFFFFFFFF
    value = ((h ^ (game & 0xFFFFFFFF)) * 16777619) & 0xFFFFFFFF
    return value - (1 << 32) if value >= (1 << 31) else value


def _entry_status(entry):
    """对齐状态只认 index.json 里 replay 一栏：fully_matched 为真是对齐，有 replay 但没全对上是部分，没查过是没有。"""
    replay = entry.get("replay")
    if not isinstance(replay, dict):
        return "unchecked", None
    if replay.get("fully_matched") is True:
        return "aligned", replay
    return "partial", replay


def _recorded_action(step):
    source = step.get("source") or {}
    target = step.get("target") or {}
    return {
        "source": source.get("card"), "source_zone": source.get("zone"), "source_pos": source.get("pos"),
        "target": target.get("card"), "target_pos": target.get("pos"),
        "position": step.get("position"), "pick": step.get("pick"), "choice": step.get("choice"), "keep": None,
    }


def _candidate(entry, record, status, step, seat, turn, kind, block, action):
    return {
        "file": entry["file"], "session": entry["session"], "game": entry["game"], "step": step, "turn": turn,
        "seat": seat, "phase": "mulligan" if step == -1 else "action",
        "kind": kind, "block": block, "action": action,
        # 牌表版本与家族在日志写的记录里没有，留空给提炼题库的那一步填；职业先从索引带过来方便挑局。
        "deck_version": {"1": None, "2": None}, "deck_family": {"1": None, "2": None},
        "seed": group_seed(record["source"].get("session"), record["source"].get("game", 0)),
        "aligned": status == "aligned",
    }


def collect_candidates(store_dir, partial=False):
    """从匿名记录库逐决策抽候选，两个座位都取。只收 index.json 里重演全对上的局；--partial 连部分对齐的局也收，
    但只要第一处对不上之前的步。local_won、winner 只进 games 当来源元数据，不进候选。"""
    store_dir = Path(store_dir)
    index = load_json(store_dir / "index.json")
    if index.get("format") != STORE_FORMAT or not isinstance(index.get("entries"), list):
        raise BankError([f"index.json: expected format {STORE_FORMAT!r} with an entries list"])
    games, candidates = [], []
    for entry in index["entries"]:
        status, replay = _entry_status(entry)
        included = status == "aligned" or (partial and status == "partial")
        players = entry.get("players") or {}
        game = {
            "file": entry["file"], "session": entry["session"], "game": entry["game"],
            "local_player": entry["local_player"], "winner": entry.get("winner"), "local_won": entry.get("local_won"),
            "classes": {seat: (players.get(seat) or {}).get("class") for seat in ("1", "2")},
            "steps": entry["steps"], "status": status, "first_mismatch_step": (replay or {}).get("first_mismatch_step"),
            "candidates": {"1": 0, "2": 0},
        }
        games.append(game)
        if not included:
            continue
        record = load_json(store_dir / "records" / entry["file"])
        if record.get("format") != RECORD_FORMAT:
            raise BankError([f"{entry['file']}: expected format {RECORD_FORMAT!r}"])
        steps = record["steps"]
        # 对齐的局全收；部分的局只收第一处对不上之前的决定，那之前的局面引擎重演是干净走到的。
        limit = len(steps) if status == "aligned" else max(0, (replay or {}).get("first_mismatch_step") or 0)
        for seat in ("1", "2"):
            mulligan = (record.get("mulligan") or {}).get(seat)
            if (status == "aligned" or limit > 0) and mulligan is not None:
                action = dict(_recorded_action({}), keep=mulligan.get("keep"))
                candidates.append(_candidate(entry, record, status, -1, int(seat), 0, "mulligan", None, action))
        for i, step in enumerate(steps[:limit]):
            if step.get("kind") not in DECISION_KINDS:
                continue
            candidates.append(_candidate(entry, record, status, i, step["actor"], step["turn"],
                                         step["kind"], step.get("block"), _recorded_action(step)))
    for candidate in candidates:
        next(game for game in games if game["file"] == candidate["file"])["candidates"][str(candidate["seat"])] += 1
    summary = _collect_summary(games, candidates, partial)
    return {"format": CANDIDATES_FORMAT, "store_format": index["format"], "partial": partial,
            "games": games, "candidates": candidates, "summary": summary}


def _collect_summary(games, candidates, partial):
    by_seat = Counter(str(c["seat"]) for c in candidates)
    by_alignment = Counter("aligned" if c["aligned"] else "partial" for c in candidates)
    by_class = Counter()
    classes = {game["file"]: game["classes"] for game in games}
    for c in candidates:
        by_class[classes[c["file"]][str(c["seat"])] or "unknown"] += 1
    # 收进来的局数按状态算，不按有没有候选算：一步都没有的对齐局也算收了，按记录的计数里也列出它。
    took = lambda g: g["status"] == "aligned" or (partial and g["status"] == "partial")  # noqa: E731
    included = sum(1 for g in games if took(g))
    return {
        "games": dict(Counter(game["status"] for game in games), total=len(games), included=included),
        "candidates": {
            "total": len(candidates),
            "by_seat": {"1": by_seat["1"], "2": by_seat["2"]},
            "by_alignment": {"aligned": by_alignment["aligned"], "partial": by_alignment["partial"]},
            "by_kind": dict(sorted(Counter(c["kind"] for c in candidates).items())),
            "by_class": dict(sorted(by_class.items())),
            "by_game": {game["file"]: dict(game["candidates"]) for game in games if took(game)},
        },
    }


def _validate_candidates(doc):
    errors = []
    _check(doc, CANDIDATES, "candidates", errors)
    if errors:
        return errors
    if doc["format"] != CANDIDATES_FORMAT:
        return [f"candidates.format: expected {CANDIDATES_FORMAT!r}, got {doc['format']!r}"]
    files = {game["file"] for game in doc["games"]}
    for i, candidate in enumerate(doc["candidates"]):
        if candidate["file"] not in files:
            errors.append(f"candidates[{i}].file: {candidate['file']!r} is not among the games")
        if candidate["seat"] not in (1, 2):
            errors.append(f"candidates[{i}].seat: {candidate['seat']} is not 1 or 2")
        if candidate["step"] < -1:
            errors.append(f"candidates[{i}].step: below -1")
    return errors


# ---- 结果与报告 -----------------------------------------------------------------------------------

RUN = {
    "id": "str", "method": frozenset(METHODS), "choice": ("str", "int", "null"),
    "fallback": "bool", "elapsed_ms": NUM, "seed": ("int", "null"),
    # 引擎判定：正例看 goal_met；反例看 false_alarm（照着正例的线硬打）；defend 目标看 defended；
    # 多解的题看 route（选中哪条等价路线，-1 是判过但都不在，null 是没判）；routes_ok 是引擎核实可执行的路线数。
    "judge": {"goal_met": ("bool", "null"), "false_alarm": ("bool", "null"), "defended": ("bool", "null"),
              "route": ("int", "null"), "routes_ok": "int"},
}
RESULTS = {"format": "str", "bank": "str", "runs": [RUN]}


def load_results(path):
    results = load_json(path)
    errors = []
    _check(results, RESULTS, "results", errors)
    if not errors and results["format"] != RESULTS_FORMAT:
        errors.append(f"results.format: expected {RESULTS_FORMAT!r}, got {results['format']!r}")
    _fail(errors)
    return results


def _requires_defense(record):
    goal = record["goal"]
    return goal["kind"] == "defend" or goal["params"].get("require_defense") is True


def _metrics(run_pairs, missing_ids):
    """一组 (run, record) 的五个读数。回退的运行不进任何分子分母，单列；每项都带自己的有效分母。"""
    out = {
        "runs": len(run_pairs), "valid": 0, "fallback": 0, "fallback_ids": [], "missing": missing_ids,
        "solved": {"hit": 0, "of": 0}, "false_alarm": {"hit": 0, "of": 0}, "missed_defend": {"hit": 0, "of": 0},
        "on_route": {"hit": 0, "of": 0}, "route_validity": {"ok": 0, "total": 0},
    }
    route_seen = {}
    for run, record in run_pairs:
        if run["fallback"]:
            out["fallback"] += 1
            out["fallback_ids"].append(run["id"])
            continue
        out["valid"] += 1
        judge = run["judge"]
        if record["polarity"] == "positive" and judge["goal_met"] is not None:
            out["solved"]["of"] += 1
            out["solved"]["hit"] += judge["goal_met"] is True
        if record["polarity"] == "negative" and judge["false_alarm"] is not None:
            out["false_alarm"]["of"] += 1
            out["false_alarm"]["hit"] += judge["false_alarm"] is True
        if _requires_defense(record) and judge["defended"] is not None:
            out["missed_defend"]["of"] += 1
            out["missed_defend"]["hit"] += judge["defended"] is False
        if len(record["solutions"]) >= 2 and judge["route"] is not None:
            out["on_route"]["of"] += 1
            out["on_route"]["hit"] += judge["route"] >= 0
        if record["solutions"]:
            # 路线可执行性是题的属性，两种方式跑同一题只记一次；两个运行报的数不一致时取小的，宁可保守。
            rid = record["id"]
            route_seen[rid] = (min(route_seen[rid][0], judge["routes_ok"]), len(record["solutions"])) if rid in route_seen \
                else (judge["routes_ok"], len(record["solutions"]))
    for ok, total in route_seen.values():
        out["route_validity"]["ok"] += ok
        out["route_validity"]["total"] += total
    return out


def _level(record):
    prefix = record["id"].partition("-")[0]
    return prefix if prefix in ("L1", "L2", "L3") else "unrated"


def _level_metrics(records, pairs):
    """同一种子下正例命中且反例没有照搬才算通过，防守题还必须活下来。"""
    ids = {r["id"] for r in records}
    selected = [(run, r) for run, r in pairs if r["id"] in ids]
    metrics = _metrics(selected, sorted(ids - {run["id"] for run, _ in selected}))
    judged = {(run["id"], run["seed"]): run["judge"] for run, r in selected
              if not run["fallback"] and r["stochastic"] is None}
    hit = total = 0
    for run, r in selected:
        if r["polarity"] != "negative":
            continue
        pos = judged.get((r["pair"], run["seed"]))
        neg = judged.get((r["id"], run["seed"]))
        if not pos or not neg or pos["goal_met"] is None or neg["false_alarm"] is None:
            continue
        defense = neg["defended"] if _requires_defense(r) else True
        if defense is None:
            continue
        total += 1
        hit += pos["goal_met"] and not neg["false_alarm"] and defense
    metrics["paired"] = {"hit": hit, "of": total}
    return metrics


def report(bank, results):
    """题库配结果文件出报告：按方式、按集合、按类型各一组。结果里的题必须在题库里，同一题同一方式同一种子只跑一次。"""
    errors = []
    _check(results, RESULTS, "results", errors)
    if errors:
        raise BankError(errors)
    if results["format"] != RESULTS_FORMAT:
        raise BankError([f"results.format: expected {RESULTS_FORMAT!r}, got {results['format']!r}"])
    by_id = {}
    for record in bank["records"]:
        by_id[record["id"]] = record
    seen = set()
    pairs = []
    for i, run in enumerate(results["runs"]):
        record = by_id.get(run["id"])
        if record is None:
            errors.append(f"runs[{i}].id: {run['id']!r} is not in the bank")
            continue
        key = (run["id"], run["method"], run["seed"])
        if key in seen:
            errors.append(f"runs[{i}]: {run['id']!r} {run['method']} seed {run['seed']} runs twice")
        seen.add(key)
        pairs.append((run, record))
    _fail(errors)
    groups = defaultdict(list)
    for run, record in pairs:
        split = record["isolation"]["split"]
        groups[(run["method"], "all")].append((run, record))
        groups[(run["method"], split)].append((run, record))
        groups[(run["method"], "all", record["archetype"])].append((run, record))

    def missing(method, split, archetype=None):
        return sorted(record["id"] for record in bank["records"]
                      if (split == "all" or record["isolation"]["split"] == split)
                      and (archetype is None or record["archetype"] == archetype)
                      and not any(rec is record for run, rec in pairs if run["method"] == method))

    out = {"format": REPORT_FORMAT, "bank": results["bank"], "records": len(bank["records"]), "runs": len(pairs),
           "by_method": {}, "by_method_archetype": {}}
    for method in METHODS:
        out["by_method"][method] = {}
        for split in ("all",) + SPLITS:
            out["by_method"][method][split] = _metrics(groups.get((method, split), []), missing(method, split))
        out["by_method_archetype"][method] = {}
        for archetype in ARCHETYPES:
            if (method, "all", archetype) in groups:
                out["by_method_archetype"][method][archetype] = _metrics(groups[(method, "all", archetype)], missing(method, "all", archetype))
    levels = defaultdict(list)
    for record in bank["records"]:
        levels[record["isolation"]["split"], _level(record)].append(record)
    out["by_method_level"] = {}
    for method in METHODS:
        section = out["by_method_level"][method] = {}
        for (split, level), items in sorted(levels.items()):
            section.setdefault(split, {})[level] = _level_metrics(items, groups[method, split])
    out["stochastic"] = _stochastic(pairs, bank)
    return out


def _stochastic(pairs, bank):
    """随机依赖的题按种子列出判定，条件成功率从这里算，不并进有解命中。"""
    out = {}
    for record in bank["records"]:
        if record["stochastic"] is None:
            continue
        rows = defaultdict(list)
        for run, rec in pairs:
            if rec is record and not run["fallback"]:
                rows[run["method"]].append({"seed": run["seed"], "goal_met": run["judge"]["goal_met"]})
        out[record["id"]] = {"declared": record["stochastic"], "runs": {m: rows[m] for m in METHODS if rows[m]}}
    return out


def _ratio(part):
    return f"{part['hit']}/{part['of']}"


def format_report(rep):
    """报告的文本表：一行一组，分数是 命中/有效分母。"""
    lines = [f"records {rep['records']} runs {rep['runs']}",
             "method  split   runs valid fallback missing solved  false_alarm missed_defend on_route routes"]
    for method, splits in rep["by_method"].items():
        for split in ("all",) + SPLITS:
            m = splits[split]
            lines.append(f"{method:<7} {split:<7} {m['runs']:>4} {m['valid']:>5} {m['fallback']:>8} {len(m['missing']):>7} "
                         f"{_ratio(m['solved']):<7} {_ratio(m['false_alarm']):<11} {_ratio(m['missed_defend']):<13} "
                         f"{_ratio(m['on_route']):<9} {m['route_validity']['ok']}/{m['route_validity']['total']}")
    lines.append("method  split   level   solved false_alarm missed_defend paired fallback missing")
    for method, splits in rep["by_method_level"].items():
        for split, levels in splits.items():
            for level, m in levels.items():
                lines.append(f"{method:<7} {split:<7} {level:<7} {_ratio(m['solved']):<6} {_ratio(m['false_alarm']):<11} "
                             f"{_ratio(m['missed_defend']):<13} {_ratio(m['paired']):<6} {m['fallback']:>8} {len(m['missing']):>7}")
    return "\n".join(lines)


# ---- 牌表家族标注：真实对局的 deck_family / deck_version ----------------------------------------------

META_FILE = "data/league/wild-meta-2026-12.json"
RECORDS_DIR = "data/replay-records/records"
STRAY_TOLERANCE = 0.1      # 效果塞进手牌再打出的牌、从对手牌库偷来的牌不在牌表里；这部分占亮出的牌的一成以内仍认那副牌表
REPRINT_PREFIXES = ("CORE_", "VAN_")   # 核心系列/经典系列的重印牌：牌表写原版、记录打出重印版，认同一张
COIN = "GAME_005"


def _collectible(card):
    """牌库里的牌：可收集的卡牌 ID 最后一段全是数字（CS2_029），硬币不算；衍生物、附魔、英雄皮肤、各系列的硬币最后一段带字母
    （CS2_101t、JAIL_504t3、MUDAN_COIN1、HERO_09a）。"""
    tail = card.rsplit("_", 1)[-1]
    return card != COIN and tail.isdigit()


def _base(card):
    """重印牌折回原版 ID（CORE_CFM_790 -> CFM_790）。"""
    for prefix in REPRINT_PREFIXES:
        if card.startswith(prefix) and len(card) > len(prefix):
            return card[len(prefix):]
    return card


def load_meta_decks(path):
    """环境统计文件里的每一副牌表（原型 → 版本 → 牌表三层）：原型名、deck_id、局数、卡牌 ID 集合（含乐队经理一类的备牌，重印折回原版）。
    引擎的 DeckList 认的也是 deck_id 和原型名，题库写的家族和版本与它同一套名字。"""
    doc = load_json(path)
    decks = []
    for archetype in doc.get("archetypes", []):
        for version in archetype.get("versions", []):
            if not isinstance(version.get("cards"), list):
                continue
            cards = {_base(row["id"]) for row in version["cards"] if isinstance(row, dict) and isinstance(row.get("id"), str)}
            for band in (version.get("sideboard") or {}).values():
                cards |= {_base(pick["id"]) for pick in band if isinstance(pick, dict) and isinstance(pick.get("id"), str)}
            decks.append({"family": archetype["name"], "deck_id": version.get("deck_id"), "games": version.get("games") or 0, "cards": cards})
    if not decks:
        raise BankError([f"{Path(path).name}: no deck lists under archetypes"])
    return decks


def played_cards(record, seat):
    """一座在这局里亮出来、确定来自牌库的牌，按首见排序：换牌留下的和从手牌打出的（含战吼一类的结算步）。发现的 pick 是牌池里的，
    抽到的牌可能是效果塞回牌库的，都不算；衍生物、附魔和硬币不算；重印折回原版。"""
    seen = []

    def add(card):
        if isinstance(card, str) and _collectible(card):
            card = _base(card)
            if card not in seen:
                seen.append(card)

    mulligan = record.get("mulligan") or {}
    keep = mulligan.get(str(seat)) or mulligan.get(seat) or {}
    for card in keep.get("keep") or []:
        add(card)
    for step in record.get("steps") or []:
        if step.get("actor") != seat:
            continue
        source = step.get("source")
        if isinstance(source, dict) and source.get("zone") == "HAND":
            add(source.get("card"))
    return seen


def match_deck(played, decks, tolerance=STRAY_TOLERANCE):
    """亮出的牌都在一副牌表里就是那副；几副都装得下时取局数多的版本（deck_id 定序）。不在任何牌表里的牌容到 tolerance 比例
    （至少一张，但亮出不足四张时一张不容：样本太少，一张错的就能把原型带偏），再多就是不认识。
    返回 (牌表或 None, 不在牌表里的牌)；牌表为 None 时后者是相对最接近那副的。"""
    if not played:
        return None, []
    best = None
    for deck in decks:
        missing = [card for card in played if card not in deck["cards"]]
        order = (len(played) - len(missing), deck["games"], deck["deck_id"] or "")
        if best is None or order > best[0]:
            best = (order, deck, missing)
    _, deck, missing = best
    budget = 0 if len(played) < 4 else max(1, math.floor(tolerance * len(played)))
    return (deck, missing) if len(missing) <= budget else (None, missing)


def _record_path(file, records_dir):
    """position.file 的找法和引擎 --bank 同一条：按原样、记录目录、data/replay-records。"""
    for candidate in (Path(file), Path(records_dir) / file, Path("data/replay-records") / file):
        if candidate.is_file():
            return candidate
    return None


def annotate_families(doc, records_dir=RECORDS_DIR, decks=None, meta=META_FILE):
    """给题库记录（按 position.file）或候选（按 file）填 deck_family 和 deck_version：一座一局只看记录文件本身，
    候选同一局的多条各自填（结果一样）。已经填了的家族不动，版本为空的才填 deck_id。返回每座一行的报告：
    id、file、seat、played（亮出的牌数）、family、deck_id、missing（不在牌表里的牌）、status
    （matched / strays / unknown / no-plays / record-missing / bad-format）。"""
    if decks is None:
        decks = load_meta_decks(meta)
    if doc.get("format") == BANK_FORMAT:
        rows = [(record["id"], record["position"]) for record in doc["records"]]
        items = doc["records"]
    elif doc.get("format") == CANDIDATES_FORMAT:
        rows = [(None, candidate) for candidate in doc["candidates"]]
        items = doc["candidates"]
    else:
        raise BankError([f"expected a bank ({BANK_FORMAT}) or a candidates file ({CANDIDATES_FORMAT}), got {doc.get('format')!r}"])
    report, cache = [], {}
    for (rid, where), item in zip(rows, items):
        file = where.get("file")
        if file is None:
            continue
        if file not in cache:
            path = _record_path(file, records_dir)
            cache[file] = (path, load_json(path)) if path else (None, None)
        path, record = cache[file]
        for seat in (1, 2):
            family, version = item["deck_family"], item["deck_version"]
            row = {"id": rid, "file": file, "seat": seat, "played": 0, "family": family[str(seat)], "deck_id": version[str(seat)], "missing": [], "status": None}
            if record is None:
                row["status"] = "record-missing"
            elif record.get("format") != RECORD_FORMAT:
                row["status"] = "bad-format"
            else:
                played = played_cards(record, seat)
                row["played"] = len(played)
                deck, missing = match_deck(played, decks)
                row["missing"] = missing
                row["status"] = "no-plays" if not played else "unknown" if deck is None else "strays" if missing else "matched"
                if deck is not None:
                    # 题库的家族是必填字串，候选里可以还空着；家族已填的不动，版本只补空的（环境统计里有的版本没有 deck_id）。
                    if family[str(seat)] in (None, ""):
                        family[str(seat)] = deck["family"]
                    if version[str(seat)] in (None, "") and deck["deck_id"]:
                        version[str(seat)] = deck["deck_id"]
                    row["family"], row["deck_id"] = family[str(seat)], version[str(seat)]
            report.append(row)
    return report


def format_family_report(rows):
    lines = []
    for row in rows:
        name = row["id"] if row["id"] is not None else row["file"]
        extra = f" missing {','.join(row['missing'])}" if row["missing"] else ""
        lines.append(f"{name} p{row['seat']}: {row['status']} family={row['family']!r} deck={row['deck_id']!r} plays={row['played']}{extra}")
    return "\n".join(lines)


# ---- 命令行 ---------------------------------------------------------------------------------------

def main(argv=None):
    parser = argparse.ArgumentParser(description="K5 战术题库：校验、候选采集、牌表家族标注、报告")
    commands = parser.add_subparsers(dest="command", required=True)
    validate = commands.add_parser("validate", help="校验题库：格式、正反例配对、开发集与盲测集隔离")
    validate.add_argument("bank")
    validate.add_argument("--allow-missing-archetypes", action="store_true", help="边建边验：不要求四类齐全")
    collect = commands.add_parser("collect", help="从匿名记录库抽候选，两个座位都取")
    collect.add_argument("store")
    collect.add_argument("--out", required=True)
    collect.add_argument("--partial", action="store_true", help="连部分对齐的局也收，只收到第一处对不上之前")
    family = commands.add_parser("annotate-family", help="按记录里打出的牌对环境统计的牌表，填每座的 deck_family / deck_version")
    family.add_argument("doc", help="题库或候选清单；没给 --out 就写回原文件")
    family.add_argument("--records", default=RECORDS_DIR, help="记录文件所在目录（position.file 的找处之一）")
    family.add_argument("--meta", default=META_FILE, help="环境统计文件（原型 → 版本 → 牌表）")
    family.add_argument("--out")
    family.add_argument("--require-all", action="store_true", help="有一座对不上牌表就返回 1")
    report_cmd = commands.add_parser("report", help="题库配评测结果出报告")
    report_cmd.add_argument("bank")
    report_cmd.add_argument("results")
    report_cmd.add_argument("--out")
    args = parser.parse_args(argv)
    try:
        if args.command == "validate":
            bank = load_json(args.bank)
            errors = validate_bank(bank, require_all=not args.allow_missing_archetypes)
            if errors:
                print("\n".join(errors), file=sys.stderr)
                return 1
            unfilled = sum(1 for record in bank["records"] if record["legal"] is None)
            print(f"{len(bank['records'])} records valid; legal list unfilled in {unfilled}")
            return 0
        if args.command == "annotate-family":
            doc = load_json(args.doc)
            rows = annotate_families(doc, records_dir=args.records, meta=args.meta)
            print(format_family_report(rows))
            unfilled = sum(1 for row in rows if row["family"] in (None, ""))
            print(f"{len(rows)} seat(s); family unfilled in {unfilled}")
            dump_json(doc, args.out or args.doc)
            return 1 if args.require_all and unfilled else 0
        if args.command == "collect":
            doc = collect_candidates(args.store, partial=args.partial)
            dump_json(doc, args.out)
            print(json.dumps(doc["summary"], ensure_ascii=False, indent=1))
            return 0
        if args.command == "report":
            bank = load_bank(args.bank)
            results = load_results(args.results)
            rep = report(bank, results)
            print(format_report(rep))
            if args.out:
                dump_json(rep, args.out)
            return 0
    except BankError as error:
        print("\n".join(error.errors), file=sys.stderr)
        return 1
    return 2


if __name__ == "__main__":
    sys.exit(main())
