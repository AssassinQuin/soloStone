"""逐局 trace 指标：对手空过/空费/blunder 占比/stall 判定——gate 汇总与蒸馏权重共用口径。

trace 格式（sim/league --log-dir 逐局日志，highwin-probe 实测）：
  # deck1/# deck2/# seed/# decision/#   #k .../# result 行 + 动作行（step turn seat KIND src tgt P1 …P2…）。
口径（2026-12-27 取证批 ANALYSIS.md 定）：
  空过 = 该座该回合唯一动作是 END_TURN；空费 = END_TURN 时剩费>0 求和；
  blunder = mcts 决策里选中动作的 value 比备选最优低 ≥0.02（决策含候选行才算）；
  stall = 双方空过合计>15 或连续 ≥10 个回合双方都只 END_TURN（僵局→疲劳死，胜局统计剔除、场均回合剔除后算）。
单局用法：python -I -B tools/league/trace_metrics.py <trace.log>…
"""
import json
import re
import sys
import collections

ACTION_RE = re.compile(r"^(\d+)\s+(\d+)\s+([12])\s+([A-Z_]+)\s+(\S+)\s+(\S+)(?:\s+(\S+))?(?=\s+P1 )")
DECISION_RE = re.compile(r"# decision (\d+), turn (\d+), seat ([12]), (\d+) simulations, root visits (\d+), root value (-?[\d.]+), chose #(\d+)")
CAND_RE = re.compile(r"#   #(\d+) (\d+) ([A-Z_]+) (\S+) (\S+)  visits (\d+), prior ([\d.eE+-]+), value (-?[\d.]+)")
RESULT_RE = re.compile(r"# result: (\w+), winner (\d+), tied (\d+), turns (\d+), actions (\d+)")

BLUNDER_MARGIN = 0.02      # 选中动作比备选最优低的估值差，达到即记 blunder
STALL_PASS_LIMIT = 15      # 双方空过合计上限
STALL_RUN_LIMIT = 10       # 连续双空过回合数上限


def game_metrics(path):
    """单局 trace → 指标 dict。行/决策缺失时字段缺省并进 notes，不抛异常。"""
    line_seat = None
    decisions = []          # mcts 决策：n,turn,seat,chose,cands
    result = None
    acts = collections.defaultdict(set)   # turn+seat → 动作种类集合
    unspent = collections.defaultdict(int)  # seat → END_TURN 时剩费合计
    turns_seen = set()
    with open(path, encoding="utf-8", errors="replace") as f:
        cur = None
        for raw in f:
            line = raw.rstrip("\n")
            if line.startswith("# seed"):
                m = re.match(r"# seed (\d+), first player (\d+), (\S+) vs (\S+)", line)
                if m:
                    for g in (m.group(3), m.group(4)):
                        if g.startswith("line-"):
                            line_seat = 1 if m.group(3) == g else 2
            elif line.startswith("# decision") and "simulations" in line:
                m = DECISION_RE.match(line)
                if m:
                    cur = {"n": int(m.group(1)), "turn": int(m.group(2)), "seat": int(m.group(3)),
                           "chose": int(m.group(7)), "cands": []}
                    decisions.append(cur)
            elif line.startswith("#   #") and cur is not None:
                m = CAND_RE.match(line)
                if m:
                    cur["cands"].append({"k": int(m.group(1)), "value": float(m.group(8))})
            elif line.startswith("# result"):
                m = RESULT_RE.match(line)
                if m:
                    result = {"winner": int(m.group(2)), "tied": int(m.group(3)), "turns": int(m.group(4))}
            else:
                m = ACTION_RE.match(line)
                if m:
                    turn, seat, kind = int(m.group(2)), int(m.group(3)), m.group(4)
                    acts[(turn, seat)].add(kind)
                    turns_seen.add(turn)
                    if kind == "END_TURN":
                        mm = re.search(r"P1 (-?\d+)/(-?\d+)/(-?\d+) m(\d+)/", line)
                        if mm:
                            mana = int(mm.group(4)) if seat == 1 else None
                            m2 = re.search(r"P2 (-?\d+)/(-?\d+)/(-?\d+) m(\d+)/", line)
                            mana = int(m2.group(4)) if seat == 2 else mana
                            unspent[seat] += max(0, mana)
        # trace 无 line 策略名（mcts vs mcts 评估局）时座位识别退化为文件名 -<seat> 尾段
        if line_seat is None:
            m = re.search(r"-(\d)\.log$", path)
            line_seat = int(m.group(1)) if m else 1
    opp_seat = 2 if line_seat == 1 else 1

    def empty_passes(seat):
        return sum(1 for (t, s) in acts if s == seat and acts[(t, s)] == {"END_TURN"})

    opp_passes = empty_passes(opp_seat)
    line_passes = empty_passes(line_seat)
    opp_unspent_total = unspent[opp_seat]

    blunders = 0
    scored = 0
    for d in decisions:
        if d["seat"] != opp_seat or not d["cands"]:
            continue
        scored += 1
        ch = next((c for c in d["cands"] if c["k"] == d["chose"]), None)
        others = [c for c in d["cands"] if c["k"] != d["chose"]]
        if ch and others and max(c["value"] for c in others) > ch["value"] + BLUNDER_MARGIN:
            blunders += 1

    # stall：双空过合计超限，或连续 STALL_RUN_LIMIT 个回合双方都只 END_TURN
    both_empty = []
    for t in sorted(turns_seen):
        l_only = acts.get((t, line_seat), set()) == {"END_TURN"}
        o_only = acts.get((t, opp_seat), set()) == {"END_TURN"}
        both_empty.append(l_only and o_only)
    run = best_run = 0
    for flag in both_empty:
        run = run + 1 if flag else 0
        best_run = max(best_run, run)
    stall = (opp_passes + line_passes) > STALL_PASS_LIMIT or best_run >= STALL_RUN_LIMIT

    return {
        "path": path.split("/")[-1].split("\\")[-1],
        "line_seat": line_seat,
        "opp_seat": opp_seat,
        "turns": result["turns"] if result else None,
        "winner": result["winner"] if result else None,
        "line_won": bool(result and result["winner"] == line_seat),
        "opp_empty_passes": opp_passes,
        "opp_unspent_total": opp_unspent_total,
        "opp_blunders": blunders,
        "opp_decisions_scored": scored,
        "blunder_ratio": round(blunders / scored, 3) if scored else None,
        "stall": stall,
        "stall_best_run": best_run,
    }


def summary(metrics):
    """逐局指标列表 → 对阵汇总（gate 三数 + stall 口径）。

    wins_clean=剔 stall 的胜局数（胜局统计口径）；avg_turns_clean=剔 stall 局的场均回合
    （胜败都算——节奏指标），与 ANALYSIS.md 的「剔后约 14.3」同口径。
    """
    n = len(metrics)
    wins_all = sum(1 for m in metrics if m["line_won"])
    clean = [m for m in metrics if not m["stall"]]
    turns_clean = [m["turns"] for m in clean if m["turns"]]
    turns_all = [m["turns"] for m in metrics if m["turns"]]
    return {
        "games": n,
        "wins": wins_all,
        "wins_clean": sum(1 for m in clean if m["line_won"]),
        "stall_games": sum(1 for m in metrics if m["stall"]),
        "avg_turns_all": round(sum(turns_all) / len(turns_all), 1) if turns_all else None,
        "avg_turns_clean": round(sum(turns_clean) / len(turns_clean), 1) if turns_clean else None,
        "opp_empty_passes_avg": round(sum(m["opp_empty_passes"] for m in metrics) / n, 1) if n else None,
        "opp_unspent_total_avg": round(sum(m["opp_unspent_total"] for m in metrics) / n, 1) if n else None,
        "blunder_ratio_avg": round(
            sum(m["opp_blunders"] for m in metrics) / max(1, sum(m["opp_decisions_scored"] for m in metrics)), 3),
    }


def main(argv):
    if not argv or argv[0] in ("-h", "--help"):
        print(__doc__)
        return 0
    metrics = [game_metrics(p) for p in argv]
    for m in metrics:
        print(json.dumps(m, ensure_ascii=False))
    print(json.dumps({"summary": summary(metrics)}, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
