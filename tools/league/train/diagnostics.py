"""自训练循环的每轮自诊断（private/audit/train-audit-* 的泛化，2026-12-22）：一轮的样本（和可选的检查点）过
四层检查，警报进报告 JSON，有 critical 退出码 1——自博弈循环每轮评估必跑（autonomous-optimization-loop 第 3 步前）。

  python -I -B tools/league/train/diagnostics.py --samples <目录> --round N [--model <.pt>] --out <报告.json>
      [--tasks <tasks.tsv>] [--ab-history <历史.json>] [--ece-input <owner样本目录>] [--floor 30] [--batch 512]

L1 管线完整性（机械）：-2 访问分布写入占比、row_kinds 分块不变性与分段 kind 直方图、文件数对任务表、逐文件局数（截断）。
L2 指标判别力（统计，--model 才跑）：池化 vs 层内 concordance 落差、对手身份消融探针、平凡基线（常数 0.5、固定胜率、对阵表先验）。
L3 分布健康（机械）：自己/对手原型的决定份额（星形）、每原型出场局数（保底）、访问熵与全 0 访问（逐轮趋势点）。
L4 对局效果（统计，可选）：A/B 平台期（--ab-history）、owner 样本 ECE（--ece-input，要 --model）。

审计出处：-2 写入死代码（round1-4 全是 0）、价值头读对阵表（层内 0.58-0.65 对 池化 0.97-0.99）、星形拓扑
（round1-3 Boarlock 决定份额 100%、round4 55%）、层内 vs 池化指标落差——private/audit/train-audit-*-round4.log 与
docs/superpowers/plans/2026-12-22-self-play-training-overhaul.md。
"""
import sys
from pathlib import Path

_TOOLS = str(Path(__file__).resolve().parents[2])
if _TOOLS not in sys.path:
    sys.path.insert(0, _TOOLS)

from league.train import vc_runtime  # noqa: F401,E402  必须在 torch 之前：见那个文件的说明

import argparse  # noqa: E402
import json  # noqa: E402
import math  # noqa: E402

import numpy as np  # noqa: E402

try:
    import torch
except ImportError:
    torch = None

from league.train import samples as S  # noqa: E402

# 警报阈值：名字对着审计结论（要改先改这里）
STAR_SHARE = 0.25          # L3：单一原型的决定份额超过它 = 星形回归（审计发现 3）
ARCH_FLOOR = 30            # L3：每原型出场局数低于它 = 覆盖缺口（采样尾部保底的同一口径）
VISITS_WARN_BELOW = 0.9    # L1：mcts 决定的 -2 占比低于它 = 写入路径不稳
POOLED_GAP = 0.15          # L2：池化 − 层内 concordance 超过它 = 在读分层不读局面（审计发现 2/4）
TABLE_GAP = 0.05           # L2：层内 concordance 对对阵表基线（0.5）的差距小于它 = 在读对阵表
ABLATION_WARN = 0.05       # L2：对手身份消融的 Brier 恶化超过它 = 价值头在读身份
ABLATION_CRITICAL = 0.2    # L2：消融恶化超过它 = 价值头塌到身份查找表（审计 GPU 实测 Δ 0.334；CPU 复测 Δ 0.057）
ECE_LIMIT = 0.05           # L4：owner 样本 ECE 的判定线（autonomous-optimization-loop 的「能用」线）
PLATEAU_BAND = 0.05        # L4：A/B 连续 3 轮的最大最小差小于它 = 平台期（连续 3 轮无提升的停机线）
CHUNK_VARIANTS = (20000, 7000, 50_000)   # L1：row_kinds 三档分块必须逐位一致（2026-12-22 的分块 bug）


def alarm(layer, check, detail, severity):
    """一条警报：报告 JSON 里 alarms 数组的一项。"""
    return {"layer": layer, "check": check, "detail": detail, "severity": severity}


def read_tasks(path):
    """任务表（tag|@我方|@对方|局数，一任务一行，没有表头；loop/status.sh 的同一口径）→ (任务数, 总局数, 每任务局数)。"""
    rows, games, per = 0, 0, []
    for line in Path(path).read_text(encoding="utf-8").replace("\r\n", "\n").splitlines():
        parts = line.split("|")
        if len(parts) < 4 or not parts[0]:
            continue
        try:
            count = int(parts[3])
        except ValueError:
            continue
        rows += 1
        games += count
        per.append(count)
    return rows, games, per


def layer1_pipeline(s: S.Samples, kinds: np.ndarray, paths, tasks_path, alarms) -> dict:
    """L1 管线完整性：标签桶（-1/-2/下标）、row_kinds 分块不变性与分段直方图、文件对任务表、逐文件局数与截断。
    kinds 是调用方已算好的那份（省一次全表重算，L2 建批次还要用它）。"""
    stats = {"files": len(paths), "records": int(s.games), "decisions": int(s.decisions),
             "rows": int(s.rows), "archetypes": len(s.arch_names)}

    # 标签分布：换牌的答案是非负的「留」位掩码；普通决定 -2 是访问分布、>=0 是合法清单下标、-1 没有答案。
    mull = np.asarray(s.kind) == 0
    play = ~mull
    lab = np.asarray(s.label)
    buckets = dict(mulligan_decisions=int(mull.sum()),
                   mulligan_labelled=int((mull & (lab >= 0)).sum()),
                   mulligan_none=int((mull & (lab == -1)).sum()),
                   play_decisions=int(play.sum()),
                   play_visits=int((play & (lab == -2)).sum()),
                   play_index=int((play & (lab >= 0)).sum()),
                   play_none=int((play & (lab == -1)).sum()))
    stats["labels"] = buckets
    play_total = buckets["play_decisions"]
    if play_total:
        share = buckets["play_visits"] / play_total
        stats["visits_share_of_play"] = share
        if share == 0:
            alarms.append(alarm("L1", "visits-write",
                                f"普通决定的访问分布（label -2）占比 0%（{buckets['play_visits']}/{play_total}）：写入路径断"
                                "（RecordingPolicy → Sampling 的 -2 路），本轮样本训不了 policy 蒸馏——审计发现 1 的自动版", "critical"))
        elif share < VISITS_WARN_BELOW:
            alarms.append(alarm("L1", "visits-write",
                                f"普通决定的访问分布占比 {share:.1%}（期望 ~100%，{buckets['play_visits']}/{play_total}）："
                                "部分决定没写 -2（回退或写路径不稳），policy 蒸馏的信号变稀", "warn"))

    # row_kinds 分块不变性：换 KIND_CHUNK 重算，和调用方那一份逐位比（回归 2026-12-22 的 chunk-position bug）。
    old = S.KIND_CHUNK
    mismatched = []
    try:
        for chunk in CHUNK_VARIANTS:
            if chunk == old:
                continue
            S.KIND_CHUNK = chunk
            other = s.row_kinds()
            if not np.array_equal(kinds, other):
                where = int(np.flatnonzero(kinds != other)[0])
                mismatched.append((chunk, where))
    finally:
        S.KIND_CHUNK = old
    stats["row_kinds_chunk_invariant"] = not mismatched
    for chunk, where in mismatched:
        alarms.append(alarm("L1", "row-kinds-chunk",
                            f"row_kinds 在 KIND_CHUNK={chunk} 与 {old} 产出不一致（首个差异在第 {where} 行）：分块位置 bug", "critical"))

    # 分段 kind 直方图：每个 KIND_CHUNK 段里 kind==0 的行必须等于该段的决定数（每个决定的第 0 行都是全局行）；
    # 一段全 0（或对不上）= 分块错位，这段的 kind 不可信。
    segments, seg_bad = [], []
    for lo in range(0, s.decisions, S.KIND_CHUNK):
        hi = min(lo + S.KIND_CHUNK, s.decisions)
        hist = np.bincount(kinds[s.start[lo]:s.start[hi]], minlength=S.KINDS)
        ok = int(hist[0]) == hi - lo
        segments.append({"first_decision": int(lo), "decisions": int(hi - lo),
                         "hist": [int(x) for x in hist], "global_rows_match": ok})
        if not ok:
            seg_bad.append(lo)
    stats["kind_histograms_by_segment"] = segments
    if seg_bad:
        alarms.append(alarm("L1", "row-kinds-segment",
                            f"{len(seg_bad)} 段（起点 {seg_bad[:5]}）的 kind==0 行数与决定数对不上：row_kinds 分段错位", "critical"))

    # 文件对任务表（每任务两份：seat1 + seat2），逐文件局数（应等于它任务的局数；0 局 = 截断或空跑）。
    unfinished = int((np.asarray(s.finished) != 1).sum())
    per_file = np.bincount(np.asarray(s.source).astype(np.int64), minlength=len(paths))
    stats["unfinished_records"] = unfinished
    stats["games_per_file"] = {"min": int(per_file.min()), "median": float(np.median(per_file)), "max": int(per_file.max())}
    if unfinished:
        alarms.append(alarm("L1", "unfinished", f"{unfinished} 份记录没打完（finished != 1）：采样停了或局崩了", "warn"))
    if tasks_path is None:
        stats["tasks"] = None
    else:
        n_tasks, task_games, per_task = read_tasks(tasks_path)
        stats["tasks"] = {"path": str(tasks_path), "rows": n_tasks, "games": task_games,
                          "expected_files": 2 * n_tasks, "expected_records": 2 * task_games}
        if len(paths) != 2 * n_tasks:
            alarms.append(alarm("L1", "files-vs-tasks",
                                f"样本文件 {len(paths)} 份 != 2×任务数 {n_tasks}={2 * n_tasks}：有任务没落盘或多了文件", "warn"))
        elif int(s.games) != 2 * task_games:
            alarms.append(alarm("L1", "records-vs-tasks",
                                f"记录 {int(s.games)} 局 != 任务表期望 {2 * task_games} 局（{n_tasks} 任务×2 座位）：局数对不上", "warn"))
        else:                                   # 文件按名字排序后两份一任务（games-<种子>-seat1/2），逐对核局数
            wrong = [(2 * i, int(per_file[2 * i]), int(per_file[2 * i + 1]), per_task[i])
                     for i in range(n_tasks) if 2 * i + 1 < len(paths)
                     and (per_file[2 * i] != per_task[i] or per_file[2 * i + 1] != per_task[i])]
            if wrong:
                shown = "; ".join(f"文件#{a}: {b}+{c} 局, 任务 {d} 局" for a, b, c, d in wrong[:5])
                alarms.append(alarm("L1", "per-file-games",
                                    f"{len(wrong)} 个任务的文件局数与任务表对不上（截断？）：{shown}", "warn"))
    return stats


def layer3_distribution(s: S.Samples, alarms, floor: int = ARCH_FLOOR) -> dict:
    """L3 分布健康：原型决定份额（星形回归）、每原型出场局数（保底覆盖）、访问熵与全 0 访问（趋势点，不设阈值）。"""
    names = s.arch_names
    dec_g = np.bincount(s.game, minlength=s.games).astype(np.float64)
    total = max(float(dec_g.sum()), 1.0)
    at_games = np.arange(s.games)                 # 照样本契约按局取（synthetic 的 their_arch 是按决定长的，取前 G 个同值）
    mine_arch = np.asarray(s.mine_arch)[at_games]
    their_arch = np.asarray(s.their_arch)[at_games]
    stats = {"archetypes": len(names), "decisions": int(s.decisions)}

    for side, column in (("mine", mine_arch), ("their", their_arch)):
        table = {names[a]: round(float(dec_g[column == a].sum()) / total, 4) for a in range(len(names)) if (column == a).any()}
        stats[f"decision_share_{side}"] = table
        star = {name: share for name, share in table.items() if share > STAR_SHARE}
        if star:
            worst = max(star.items(), key=lambda kv: kv[1])
            alarms.append(alarm("L3", "star-share",
                                f"{side} 座位的决定份额 {'; '.join(f'{n} {v:.1%}' for n, v in star.items())}"
                                f"——单一原型超过 {STAR_SHARE:.0%}（最重 {worst[0]} {worst[1]:.1%}）：星形回归，"
                                "数据回到单卡组中心（审计发现 3 的自动版）", "critical"))

    # 每原型出场局数：出场 = 记过一局（任一座位）；保底看任一座位的 min（对手侧是采样保底给的那一份）。
    games_mine = np.bincount(mine_arch[mine_arch >= 0].astype(np.int64), minlength=len(names))
    games_any = np.bincount(np.concatenate([mine_arch[mine_arch >= 0], their_arch[their_arch >= 0]]).astype(np.int64),
                            minlength=len(names))
    stats["games_per_archetype"] = {
        "as_mine": {"min": int(games_mine.min()), "median": float(np.median(games_mine)), "max": int(games_mine.max())},
        "any_seat": {"min": int(games_any.min()), "median": float(np.median(games_any)), "max": int(games_any.max())}}
    short = [f"{names[a]}:{int(games_any[a])}" for a in range(len(names)) if games_any[a] < floor]
    if short:
        alarms.append(alarm("L3", "archetype-floor",
                            f"{len(short)} 个原型出场局数低于保底 {floor}（min {int(games_any.min())}，中位 "
                            f"{float(np.median(games_any)):.0f}，max {int(games_any.max())}）：{'、'.join(short[:12])}"
                            f"{'…' if len(short) > 12 else ''}——覆盖缺口，这些对局的层内指标不可下结论", "warn"))

    # 访问熵：-2 决定的根访问分布归一化熵（均值）与 top-1 份额——逐轮趋势数据点，不报警；全 0 的访问是写坏了的。
    # 语义注（2026-12-24 Gumbel 起）：样本里的计数是改进策略的量化分布（不再是原始访问数）——熵/top-1 读的是它，
    # 逐轮对比只该在同语义段内比（文件 tag 带 gumbel=  可分桶）。
    idx = np.nonzero(np.asarray(s.label) == -2)[0]
    ent, top, zero, missing = [], [], 0, 0
    for i in idx:
        v = s.visits[i]
        if v is None:
            missing += 1
            continue
        v = np.asarray(v, dtype=np.float64)
        if v.sum() <= 0:
            zero += 1
            continue
        p = v / v.sum()
        nz = p[p > 0]
        ent.append(float(-(nz * np.log(nz)).sum() / math.log(max(len(v), 2))))
        top.append(float(p.max()))
    stats["visits_entropy"] = {"decisions_with_visits": int(len(idx)),
                               "mean_normalized_entropy": round(float(np.mean(ent)), 4) if ent else None,
                               "mean_top1_share": round(float(np.mean(top)), 4) if top else None,
                               "all_zero": zero, "missing_array": missing}
    if idx.size and zero / len(idx) > 0.01:
        alarms.append(alarm("L3", "visits-zero",
                            f"{zero}/{len(idx)} 个 -2 决定的访问分布全 0：写出来的分布没有内容（搜索没动或写坏了）", "warn"))
    return stats


def layer2_discrimination(s: S.Samples, kinds: np.ndarray, model, split, device, alarms, batch: int = 512, rule: str = "mod", strict: bool = False) -> dict:
    """L2 指标判别力：留出决定上池化 vs 层内 concordance 的落差、对手身份消融探针、平凡基线
    （常数 0.5、固定胜率、对阵表先验）。split 是 (mod, below)，rule 是检查点里的切分规则键；
    torch 不在的环境不会走到这里（main 拦下）。"""
    from league.train import batches as B          # batches/evaluation 都拉着 torch：用到才 import（无 torch 的环境只跑 L1/L3）
    from league.train import evaluation as E

    mod, below = split
    hold_game = B.holdout_mask(s.seed, mod, below, rule=rule)
    _, hold_idx, admitted, _ = B.sample_partition(s, hold_game, strict=strict)
    hold_game &= admitted
    stats = {"split": {"mod": int(mod), "below": int(below), "rule": rule}, "holdout_records": int(hold_game.sum()),
             "holdout_decisions": int(len(hold_idx))}
    if not len(hold_idx):
        alarms.append(alarm("L2", "holdout-empty", "留出侧没有可用的决定（切分规则对不上这批种子？）", "warn"))
        return stats
    t = B.targets(s)
    p = B.predict(model, s, kinds, hold_idx, device, batch, t)
    if "value" not in p:
        alarms.append(alarm("L2", "no-value-head", "检查点没有 value 头，判别力层没有可读的输出", "warn"))
        return stats
    if not t.has_outcome[hold_idx].any():
        alarms.append(alarm("L2", "no-outcome", "留出决定没有一局打完的（没有真实胜负），判别力没有标签可比", "warn"))
        return stats
    val = np.asarray(p["value"], dtype=np.float64)
    known = t.has_outcome[hold_idx]
    y = t.outcome[hold_idx].astype(np.float64)
    strata = E.matchup_strata(s, s.game[hold_idx])
    stage = B.stage_of(s, hold_idx)

    def scores(prediction, mask):
        """一组决定上的池化 concordance、Brier、层内 concordance（含配对数）。"""
        picked = mask & known
        got = {"decisions": int(picked.sum())}
        if picked.sum():
            got["pooled_concordance"] = E._pairwise_concordance(prediction[picked], y[picked])
            got["brier"] = float(((prediction[picked] - y[picked]) ** 2).mean())
            within = E.within_matchup_concordance(prediction[picked], y[picked], strata[picked])
            got.update(within_concordance=within["concordance"], within_pairs=within["pairs"], within_matchups=within["matchups"])
        return got

    stats["model"] = scores(val, np.ones(len(hold_idx), dtype=bool))
    stats["by_stage"] = {}
    gap_hits = []
    table_hits = []
    for i, name in enumerate(E.STAGES):
        mask = stage == i
        row = stats["by_stage"][name] = scores(val, mask)
        pooled, within = row.get("pooled_concordance"), row.get("within_concordance")
        if pooled == pooled and within == within and pooled - within > POOLED_GAP:
            gap_hits.append(f"{name} 池化 {pooled:.4f} 对 层内 {within:.4f}（落差 {pooled - within:.3f}）")
    overall = stats["model"]
    if overall.get("pooled_concordance", float("nan")) - overall.get("within_concordance", float("nan")) > POOLED_GAP:
        gap_hits.append(f"全部 池化 {overall['pooled_concordance']:.4f} 对 层内 {overall['within_concordance']:.4f}"
                        f"（落差 {overall['pooled_concordance'] - overall['within_concordance']:.3f}）")
    if gap_hits:
        alarms.append(alarm("L2", "pooled-vs-within",
                            " > ".join(gap_hits) + f"——落差超过 {POOLED_GAP}：模型在读分层不读局面"
                            "（审计发现 2/4 的自动版）", "critical"))

    # 平凡基线：常数 0.5、固定胜率（训练局按（牌表、对方、先后手）回退查表）、对阵表先验（训练局按阵求平均胜率，
    # 同阵少于 5 局退到总体）。对阵表先验在阵内是常数，它的层内 concordance 恒 0.5——模型的层内要高出 0.05 才算读了局面。
    train_games = np.nonzero(~hold_game)[0]
    fixed = E.FixedWinRate(s, train_games)
    rs = s.record_seat()
    finished = s.finished[train_games] == 1
    won = (s.winner[train_games] == rs[train_games]).astype(np.float64)
    won[finished & (s.winner[train_games] == 0)] = 0.5
    record_strata = E.matchup_strata(s, train_games)
    table = {}
    for key, value in zip(record_strata[finished], won[finished]):
        table.setdefault(key, []).append(float(value))
    prior = float(np.mean(won[finished])) if finished.any() else 0.5
    lookup = {key: float(np.mean(values)) for key, values in table.items() if len(values) >= 5}
    table_base = np.array([lookup.get(key, prior) for key in strata])
    bases = {"constant 0.5": np.full(len(hold_idx), 0.5), "fixed win rate": fixed(s, hold_idx).astype(np.float64),
             "matchup table prior": table_base}
    stats["baselines"] = {name: scores(base, np.ones(len(hold_idx), dtype=bool)) for name, base in bases.items()}
    table_within = stats["baselines"]["matchup table prior"].get("within_concordance", 0.5)
    for name, row in [("全部", overall), *((k, v) for k, v in stats["by_stage"].items())]:
        within = row.get("within_concordance")
        if within == within and within - table_within < TABLE_GAP:
            table_hits.append(f"{name} 层内 {within:.4f} 对 对阵表基线 {table_within:.4f}（差 {within - table_within:.3f}）")
    if table_hits:
        alarms.append(alarm("L2", "matchup-table",
                            "；".join(table_hits) + f"——层内对对阵表先验的差距小于 {TABLE_GAP}：在读对阵表", "warn"))

    # 消融探针：对手候选身份置空（和训练期身份 dropout 同一个 drop_identity）后的 Brier——恶化大 = 价值头在读身份。
    ablated = E.predict_without_identity(model, s, kinds, hold_idx, device, t, batch, "opponent").astype(np.float64)
    brier_full = overall["brier"]
    brier_abl = float(((ablated[known] - y[known]) ** 2).mean())
    delta = brier_abl - brier_full
    stats["identity_ablation_opponent"] = {"brier_full": brier_full, "brier_without_identity": brier_abl, "delta": delta}
    if delta > ABLATION_CRITICAL:
        alarms.append(alarm("L2", "identity-ablation",
                            f"对手身份消融 Brier {brier_abl:.4f} 对 全输入 {brier_full:.4f}（Δ {delta:.3f} > "
                            f"{ABLATION_CRITICAL}）：价值头塌到身份查找表，局面读不出胜败（审计发现 2 的探针）", "critical"))
    elif delta > ABLATION_WARN:
        alarms.append(alarm("L2", "identity-ablation",
                            f"对手身份消融 Brier {brier_abl:.4f} 对 全输入 {brier_full:.4f}（Δ {delta:.3f} > "
                            f"{ABLATION_WARN}）：价值头部分在读身份", "warn"))
    return stats


def layer4_plateau(history_path, alarms) -> dict:
    """L4 平台期检测：--ab-history 的 JSON（{轮: 胜率}、[胜率…] 或 [{"round": N, "vs_baseline": x}…]，
    百分数自动折回 0-1）最后 3 个值的最大最小差小于 PLATEAU_BAND = 平台期。"""
    raw = json.loads(Path(history_path).read_text(encoding="utf-8-sig"))   # utf-8-sig：PowerShell 写的文件带 BOM 也读
    rows = []
    if isinstance(raw, dict):                      # {轮: 胜率}；解析不了的条目跳过
        for key, value in raw.items():
            try:
                rows.append((int(key), float(value)))
            except (TypeError, ValueError):
                continue
        rows.sort()
    else:                                          # [胜率…] 或 [{"round": N, "vs_baseline": x}…]
        for i, row in enumerate(raw):
            if isinstance(row, dict):
                if row.get("value") is None and row.get("vs_baseline") is None:
                    continue
                rows.append((int(row.get("round", i)), float(row.get("vs_baseline", row.get("value")))))
            else:
                rows.append((i, float(row)))
    values = [v / 100.0 if v > 1.0 else v for _, v in rows]
    stats = {"history": values, "checked": None}
    if len(values) >= 3:
        last3 = values[-3:]
        spread = max(last3) - min(last3)
        stats["checked"] = {"last3": last3, "spread": spread}
        if spread < PLATEAU_BAND:
            alarms.append(alarm("L4", "plateau",
                                "A/B 连续 3 轮在 5 个百分点内（" + ", ".join(f"{v:.1%}" for v in last3)
                                + f"，极差 {spread:.3f}）：平台期——连续 3 轮无提升要提架构变更方案（停机线）", "warn"))
    return stats


def owner_ece(s_own: S.Samples, kinds: np.ndarray, model, device, alarms, batch: int = 512) -> dict:
    """L4 owner 样本 ECE：真实记录转的样本上模型的校准误差——判定线 ECE_LIMIT（「能用」线之一）。"""
    from league.train import batches as B
    from league.train import evaluation as E

    idx = B.usable(s_own)
    t = B.targets(s_own)
    p = B.predict(model, s_own, kinds, idx, device, batch, t)
    known = t.has_outcome[idx]
    if not known.any():
        return {"decisions": 0, "ece": None}
    pred = np.asarray(p["value"], dtype=np.float64)[known]
    outcome = t.outcome[idx][known].astype(np.float64)
    bins, ece = E.calibration(pred, outcome, s_own.game[idx][known])
    stats = {"records": int(s_own.games), "decisions": int(known.sum()), "ece": float(ece),
             "brier": float(((pred - outcome) ** 2).mean())}
    if ece > ECE_LIMIT:
        alarms.append(alarm("L4", "owner-ece",
                            f"owner 样本 ECE {ece:.4f} > {ECE_LIMIT}（{stats['decisions']} 个决定）：真实记录上校准不达标", "warn"))
    return stats


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="自训练循环的每轮自诊断（四层检查，critical 退出码 1）")
    parser.add_argument("--samples", required=True, help="这一轮的样本目录（.ls5）")
    parser.add_argument("--round", type=int, required=True, help="轮次号 N（任务表按 tasks-rN.tsv → tasks.tsv 找）")
    parser.add_argument("--model", help="检查点 .pt：给了才跑 L2（判别力）与 owner ECE")
    parser.add_argument("--out", required=True, help="报告 JSON 的落盘路径")
    parser.add_argument("--tasks", help="任务表（缺省在样本目录里找 tasks-rN.tsv，退 tasks.tsv）")
    parser.add_argument("--ab-history", help="历史 A/B 数字 JSON（平台期检测；{轮: 胜率} 或 [胜率...]）")
    parser.add_argument("--ece-input", help="owner 样本目录（真实记录转的 .ls5；要 --model）")
    parser.add_argument("--floor", type=int, default=ARCH_FLOOR, help="L3 每原型出场局数保底")
    parser.add_argument("--batch", type=int, default=512, help="L2 的批大小")
    args = parser.parse_args(argv)

    alarms = []
    stats = {"L1": {}, "L2": {}, "L3": {}, "L4": {}}
    report = {"round": args.round, "samples": args.samples, "model": args.model, "alarms": alarms, "stats": stats}

    def finish(rc):
        Path(args.out).parent.mkdir(parents=True, exist_ok=True)
        Path(args.out).write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding="utf-8")
        for a in alarms:
            print(f"[diagnostics] {a['severity'].upper()} {a['layer']}/{a['check']}: {a['detail']}", flush=True)
        print(f"[diagnostics] round {args.round}: {len(alarms)} 条警报"
              f"（critical {sum(1 for a in alarms if a['severity'] == 'critical')}），报告 {args.out}", flush=True)
        return rc

    directory = Path(args.samples)
    try:
        paths = S.files_in(directory)
    except ValueError as error:                        # 旧格式（samples/2、/3）混进来在这里就报
        alarms.append(alarm("L1", "samples", str(error), "critical"))
        return finish(1)
    if not paths:
        alarms.append(alarm("L1", "samples", f"{directory}: 没有 .ls5 样本文件", "critical"))
        return finish(1)
    tasks_path = args.tasks or next((directory / name for name in (f"tasks-r{args.round}.tsv", "tasks.tsv")
                                     if (directory / name).is_file()), None)
    print(f"[diagnostics] files {len(paths)}, tasks {tasks_path or '无任务表'}", flush=True)
    try:
        s = S.load(paths)
    except ValueError as error:                        # 截断的文件（没有文件尾）在 load 里就报
        alarms.append(alarm("L1", "truncated", str(error), "critical"))
        return finish(1)
    print(f"[diagnostics] records {s.games}, decisions {s.decisions}, archetypes {len(s.arch_names)}", flush=True)
    kinds = s.row_kinds()
    stats["L1"] = layer1_pipeline(s, kinds, paths, tasks_path, alarms)
    print("[diagnostics] L1 done, L3...", flush=True)
    stats["L3"] = layer3_distribution(s, alarms, args.floor)

    model = None
    device = None
    if args.model:
        if torch is None:
            stats["L2"]["skipped"] = "torch 不在这个 Python 里（训练 venv 才有）：L2/owner ECE 跳过"
        else:
            try:
                from league.train.checkpoints import load_model, read_checkpoint
                device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
                saved = read_checkpoint(args.model)
                split = (int(saved["split"]["mod"]), int(saved["split"]["below"])) if saved.get("split") else None
                rule = saved["split"].get("rule", "mod") if saved.get("split") else "mod"
                if split is None:
                    from league.train.batches import HOLDOUT_FRACTION, split_rule
                    split = split_rule(HOLDOUT_FRACTION)
                print(f"[diagnostics] model {args.model} on {device}, split mod {split[0]} below {split[1]} rule {rule}", flush=True)
                model = load_model(Path(args.model), device, card_ids=s.vocab, arch_names=s.arch_names, heads=("value",))
                print("[diagnostics] L2 (predict on held-out, ablation probe)...", flush=True)
                stats["L2"] = layer2_discrimination(s, kinds, model, split, device, alarms, args.batch, rule=rule,
                                                    strict=((saved.get("fit") or {}).get("admission") or {}).get("mode") == "strict")
            except (OSError, KeyError, ValueError, RuntimeError) as error:
                alarms.append(alarm("L2", "model-load", f"检查点读不出来或装不上：{error}", "critical"))
                return finish(1)
    else:
        stats["L2"]["skipped"] = "没有 --model：L2（判别力）与 owner ECE 跳过，L1/L3 照跑"
    if args.ece_input:
        if model is None:
            stats["L4"]["owner_ece"] = {"skipped": "要 --model 才能在 owner 样本上读数"}
        else:
            try:
                s_own = S.load(S.files_in(Path(args.ece_input)))
                print(f"[diagnostics] owner samples: {s_own.games} records, L4 ECE...", flush=True)
                stats["L4"]["owner_ece"] = owner_ece(s_own, s_own.row_kinds(), model, device, alarms, args.batch)
            except (OSError, ValueError) as error:
                alarms.append(alarm("L4", "ece-input", f"owner 样本读不出来：{error}", "warn"))
    if args.ab_history:
        stats["L4"]["plateau"] = layer4_plateau(args.ab_history, alarms)
    else:
        stats["L4"]["plateau"] = {"skipped": "没有 --ab-history"}
    return finish(1 if any(a["severity"] == "critical" for a in alarms) else 0)


if __name__ == "__main__":
    sys.exit(main())
