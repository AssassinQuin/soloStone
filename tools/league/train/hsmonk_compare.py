"""自训练循环判定线的 HSMonk 对照（主锚）：本轮自博弈样本逐原型聚合模拟胜率，对 private/hsmonk 的真实
天梯胜率（各 slug 文件的 meta.win_rate，百分数，58 = 58%）出 markdown 表与同路径 .json。原型名 → slug 的
映射在 data/league/hsmonk-slug-map.json（值 null = 无 HSMonk 对照，不进对照）。老师镜像与钉快照
（loop/ab.sh）的相对对位降为金丝雀与防漂移钉子，本轮的绝对判定看这里。

用法：python -I -B -X utf8 tools/league/train/hsmonk_compare.py --round N --out <报告.md>
      [--samples <目录>] [--tasks <任务表.tsv>] [--meta <wild-meta.json>] [--map <slug映射.json>]
      [--hsmonk <目录>] [--min-games 50]

座位归属（sim/league/Program.cs 的采样写文件处核实，round-5 实数据复核过）：--deck 落 Player1、
--opponent 落 Player2，先手按局奇偶轮换而牌表与座位的绑定不换；games-<种子>-seat1.ls4 记 seat1（=DECK
侧）、games-<种子>-seat2.ls4 记 seat2（=OPP 侧）；winner 是座位号（1/2，0 平局）。种子 = SEED_BASE +
(任务行号-1)×1000，SEED_BASE = 42000+(N-2)*42000（loop/sample.sh 同一口径）。记账以样本自己的
mine_arch（记录座位的原型）为准、任务表的 DECK/OPP 交叉核对，对不上的行进报告的 seat_mismatch；
裸 ID 的任务行（本地真实卡组清单）没有原型名，归入报告的「本地清单」小节，不进对照。
"""
import argparse
import json
import math
import struct
import sys
from pathlib import Path

_TOOLS = str(Path(__file__).resolve().parents[2])
if _TOOLS not in sys.path:
    sys.path.insert(0, _TOOLS)

from league.train import samples as S  # noqa: E402

WILSON_Z = 1.959963984540054                 # Wilson 95% 区间的 z
META_DEFAULT = "data/league/wild-meta-2026-12.json"
MAP_DEFAULT = "data/league/hsmonk-slug-map.json"
HSMONK_DEFAULT = "private/hsmonk"
MIN_GAMES_DEFAULT = 50


def wilson(wins, n):
    """胜率的 Wilson 95% 区间（WILSON_Z）：返回 (下沿, 上沿)，截在 0-1；n 为 0 时是整个区间。"""
    if n <= 0:
        return 0.0, 1.0
    p = wins / n
    z2 = WILSON_Z * WILSON_Z
    denom = 1.0 + z2 / n
    centre = (p + z2 / (2 * n)) / denom
    half = WILSON_Z / denom * math.sqrt(p * (1 - p) / n + z2 / (4 * n * n))
    return max(0.0, centre - half), min(1.0, centre + half)


def load_map(path):
    """原型名 → hsmonk slug 的映射表：值是串或 null，别的类型报错（转录错误的闸）。"""
    raw = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    out = {}
    for name, slug in raw.items():
        if slug is not None and not isinstance(slug, str):
            raise SystemExit(f"{path}: 原型 {name} 的 slug 既不是串也不是 null")
        out[name] = slug
    return out


def hsmonk_win_rate(hsmonk_dir, slug):
    """slug 页的 meta.win_rate（百分数）：文件缺、meta 缺或字段缺/不是数都返回 None（该行无对照）。"""
    path = Path(hsmonk_dir) / f"{slug}.json"
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return None
    rate = (data.get("meta") or {}).get("win_rate")
    if isinstance(rate, bool) or not isinstance(rate, (int, float)):
        return None
    return float(rate)


def read_tasks(path):
    """任务表（TAG|DECK|OPP|局数，无表头，容忍 CRLF）→ (行号从 1, tag, deck, opp, 局数) 的清单。"""
    rows = []
    for line in Path(path).read_text(encoding="utf-8").replace("\r\n", "\n").splitlines():
        parts = line.split("|")
        if len(parts) < 4 or not parts[0]:
            continue
        try:
            games = int(parts[3])
        except ValueError:
            continue
        rows.append((len(rows) + 1, parts[0], parts[1], parts[2], games))
    return rows


def seed_of(seed_base, line_no):
    """任务行号的采样种子（sample.sh 的口径）：SEED_BASE + (行号-1)×1000。"""
    return seed_base + (line_no - 1) * 1000


def collect(samples_dir, rows, seed_base):
    """逐任务行读两份座位样本、按座位原型记账。座位归属：seat1 文件 = DECK 侧、seat2 文件 = OPP 侧
    （模块文档字符串的结论）；记账用样本自己的 mine_arch，与任务表名字对不上进 seat_mismatch。
    缺文件与读不了的文件计数跳过（采样在跑时的半截目录要能出报告）。返回汇总 dict：
    tally（原型名 → 计数）、files（expected_rows/found/missing/read_errors/games）、local（本地行）、
    seat_mismatch、short_files（文件局数与任务表对不上）。"""
    directory = Path(samples_dir)
    tally = {}
    files = {"expected_rows": 0, "found": 0, "missing": 0, "read_errors": 0, "games": 0}
    local, seat_mismatch, short_files = {}, [], []
    for line_no, tag, deck, opp, games in rows:
        if not deck.startswith("@") or not opp.startswith("@"):
            # 本地行（裸 ID）：按 tag 归组，一行配对一条（pairs.py 的同一对拆 3 行种子）。
            group = local.setdefault(tag, {"deck": deck, "opp": opp, "rows": 0, "games": 0, "files": 0})
            group["rows"] += 1
            group["games"] += games
            for seat in (1, 2):
                if (directory / f"games-{seed_of(seed_base, line_no)}-seat{seat}.ls4").is_file():
                    group["files"] += 1
            continue
        files["expected_rows"] += 1
        for seat, expected in ((1, deck[1:]), (2, opp[1:])):
            path = directory / f"games-{seed_of(seed_base, line_no)}-seat{seat}.ls4"
            if not path.is_file():
                files["missing"] += 1
                continue
            try:
                arch = {}
                _, _, cols, _ = S.read(path, arch_out=arch)
            except (ValueError, OSError, struct.error) as error:
                files["read_errors"] += 1
                print(f"[hsmonk] 跳过读不了的 {path.name}: {error}", file=sys.stderr, flush=True)
                continue
            files["found"] += 1
            names = arch.get("names") or []
            count = len(cols["winner"])
            if count != games:
                short_files.append({"file": path.name, "games": count, "expected": games})
            files["games"] += count
            wrong = 0
            for g in range(count):
                arch_at = int(cols["mine_arch"][g])
                name = names[arch_at] if 0 <= arch_at < len(names) else None
                if name is None:
                    files["arch_missing"] = files.get("arch_missing", 0) + 1
                    continue
                if name != expected:
                    wrong += 1
                entry = tally.setdefault(name, {"games": 0, "n": 0, "wins": 0, "ties": 0, "unfinished": 0})
                entry["games"] += 1
                finished = int(cols["finished"][g]) == 1
                winner = int(cols["winner"][g])
                if not finished:
                    entry["unfinished"] += 1
                elif winner == 0:                     # 打完的平局：不进 n（ab.sh 的判定同一口径）
                    entry["ties"] += 1
                else:
                    entry["n"] += 1
                    entry["wins"] += 1 if winner == seat else 0
            if wrong:
                seat_mismatch.append({"file": path.name, "games": count, "expected": expected,
                                      "mismatched": wrong})
    return {"tally": tally, "files": files, "local": list(local.values()), "seat_mismatch": seat_mismatch,
            "short_files": short_files}


def summarize(data, meta_path, slug_map, hsmonk_dir, min_games):
    """逐原型对上 share_all 与 HSMonk，出表行、聚合约简与最终判定行。

    聚合口径：只收「有 slug 对照、meta.win_rate 拿得到、n ≥ min_games、share_all > 0」的原型；
    权重 = wild-meta 的 share_all（环境占比），sim 加权胜率与 HSMonk 加权胜率各按它加权，区间用
    可用原型的池化局数（Σ胜/Σ局）的 Wilson——区间是「按局的」读数，加权均值是「按环境占比的」读数。
    判定 = sim 区间下沿 ≥ HSMonk（逐原型与聚合同一比法）。"""
    meta = json.loads(Path(meta_path).read_text(encoding="utf-8-sig"))
    shares = {a["name"]: a.get("share_all") for a in meta["archetypes"]}
    entries = []
    for name, counts in data["tally"].items():
        slug = slug_map.get(name)
        hs = hsmonk_win_rate(hsmonk_dir, slug) if slug else None
        rate = counts["wins"] / counts["n"] if counts["n"] else None
        low, high = wilson(counts["wins"], counts["n"])
        weight = shares.get(name)
        sufficient = counts["n"] >= min_games
        usable = bool(sufficient and slug and hs is not None
                      and isinstance(weight, (int, float)) and weight > 0)
        entries.append({
            "name": name, "slug": slug, "share_all": weight,
            "games": counts["games"], "n": counts["n"], "wins": counts["wins"],
            "ties": counts["ties"], "unfinished": counts["unfinished"],
            "rate": rate, "wilson_low": low, "wilson_high": high,
            "hsmonk": hs,
            "delta": (rate * 100 - hs) if (rate is not None and hs is not None) else None,
            "sufficient": sufficient, "usable": usable,
            "verdict": (("PASS" if low * 100 >= hs else "FAIL") if usable else None),
        })
    entries.sort(key=lambda e: (-(e["share_all"] if isinstance(e["share_all"], (int, float)) else 0), e["name"]))
    usable = [e for e in entries if e["usable"]]
    wsum = sum(e["share_all"] for e in usable)
    n_pool = sum(e["n"] for e in usable)
    wins_pool = sum(e["wins"] for e in usable)
    low_pool, high_pool = wilson(wins_pool, n_pool)
    rate_weighted = sum(e["share_all"] * e["rate"] for e in usable) / wsum if wsum else None
    hs_weighted = sum(e["share_all"] * e["hsmonk"] for e in usable) / wsum if wsum else None
    aggregate = {"usable": len(usable), "weight_sum": wsum, "n_pool": n_pool, "wins_pool": wins_pool,
                 "rate_weighted": rate_weighted, "wilson_low": low_pool, "wilson_high": high_pool,
                 "hsmonk_weighted": hs_weighted,
                 "verdict": ("PASS" if hs_weighted is not None and low_pool * 100 >= hs_weighted else "FAIL")
                 if hs_weighted is not None else None}
    passed = sum(1 for e in usable if e["verdict"] == "PASS")
    verdict = {"per_archetype": {"passed": passed, "compared": len(usable)}, "aggregate": aggregate}
    return {"entries": entries, "aggregate": aggregate, "verdict": verdict}


def render(round_n, samples_dir, tasks_path, seed_base, min_games, data, summary):
    """报告的 markdown：头部（口径与座位归属）、逐原型表、本地清单小节、聚合约简与最终判定行。"""
    files = data["files"]
    lines = [f"# round-{round_n} HSMonk 对照（判定线主锚）", "",
             f"- 样本目录 `{samples_dir}`；任务表 `{tasks_path}`；种子基 {seed_base}（种子 = 基 + (行号-1)×1000）；min-games {min_games}",
             f"- 座位归属（sim/league/Program.cs 核实）：seat1 文件记 DECK 侧、seat2 文件记 OPP 侧；胜负按座位号读 winner。",
             f"- 文件：对位任务行 {files['expected_rows']} 个（×2 座位），找到 {files['found']}、缺 {files['missing']}、"
             f"读不了 {files['read_errors']}；局数合计 {files['games']}。"]
    if data["seat_mismatch"]:
        lines.append(f"- **座位/原型对不上 {len(data['seat_mismatch'])} 份文件**（记账仍按样本侧原型）："
                     + "；".join(f"{m['file']}（期望 {m['expected']}，{m['mismatched']}/{m['games']} 局对不上）"
                                 for m in data["seat_mismatch"][:6]))
    if data["short_files"]:
        lines.append(f"- 局数与任务表对不上的文件 {len(data['short_files'])} 份："
                     + "；".join(f"{f['file']} {f['games']}≠{f['expected']}" for f in data["short_files"][:6]))
    lines += ["", "原型 | n | sim胜率 | 95%区间 | HSMonk | delta",
              "---|---|---|---|---|---"]
    for e in summary["entries"]:
        n_cell = f"{e['n']}（样本不足）" if not e["sufficient"] and e["n"] else str(e["n"])
        rate_cell = f"{e['rate'] * 100:.1f}%" if e["rate"] is not None else "—"
        span_cell = f"[{e['wilson_low'] * 100:.1f}%, {e['wilson_high'] * 100:.1f}%]"
        hs_cell = f"{e['hsmonk']:.0f}%" if e["hsmonk"] is not None else "无 HSMonk 对照"
        if e["delta"] is None:
            delta_cell = "—"
        else:
            delta_cell = f"{e['delta']:+.1f}"
        if e["verdict"]:
            delta_cell += f"（{e['verdict']}）"
        lines.append(f"{e['name']} | {n_cell} | {rate_cell} | {span_cell} | {hs_cell} | {delta_cell}")
    if data["local"]:
        lines += ["", "本地清单（裸 ID 的真实卡组行，不进对照）："]
        for row in data["local"]:
            lines.append(f"- {row['deck']} 对 {row['opp']}：{row['rows']} 个任务行、{row['games']} 局，样本文件 {row['files']}/{row['rows'] * 2}")
    agg = summary["aggregate"]
    if agg["usable"]:
        lines += ["", f"聚合（share_all 加权，可用原型 {agg['usable']} 个、权重合计 {agg['weight_sum']:.4f}）：",
                  f"- sim 加权胜率 {agg['rate_weighted'] * 100:.1f}%；池化 {agg['n_pool']} 局的 Wilson 区间 "
                  f"[{agg['wilson_low'] * 100:.1f}%, {agg['wilson_high'] * 100:.1f}%]；HSMonk 加权 {agg['hsmonk_weighted']:.1f}%"]
    per = summary["verdict"]["per_archetype"]
    if agg["usable"]:
        agg_cell = f"聚合约简 {agg['verdict']}（区间下沿 {agg['wilson_low'] * 100:.1f}% 对加权 HSMonk {agg['hsmonk_weighted']:.1f}%）"
    else:
        agg_cell = "聚合无可用原型（都缺对照或样本不足），不判"
    lines += ["", f"**HSMonk 判定：逐原型 {per['passed']}/{per['compared']} 个原型 sim 区间下沿 ≥ HSMonk；{agg_cell}。**"]
    return "\n".join(lines) + "\n"


def main(argv=None):
    """入口：按轮次派生路径，读样本 → 对照 → 写 markdown 与同路径 .json，判定行打到标准输出。"""
    parser = argparse.ArgumentParser(description="自训练循环判定线的 HSMonk 逐原型对照（主锚）")
    parser.add_argument("--round", type=int, required=True, help="轮次号 N（样本目录与任务表按它派生）")
    parser.add_argument("--out", required=True, help="markdown 报告路径（同路径 .json 也写出）")
    parser.add_argument("--samples", help="样本目录（缺省 private/train-run/selfplay/round<N>/）")
    parser.add_argument("--tasks", help="任务表（缺省样本目录里的 tasks-r<N>.tsv，退 tasks.tsv）")
    parser.add_argument("--meta", default=META_DEFAULT, help="环境统计（share_all 的来源）")
    parser.add_argument("--map", default=MAP_DEFAULT, help="原型名 → hsmonk slug 的映射表")
    parser.add_argument("--hsmonk", default=HSMONK_DEFAULT, help="hsmonk slug 页的目录")
    parser.add_argument("--min-games", type=int, default=MIN_GAMES_DEFAULT, help="进对照与聚合的局数下限")
    args = parser.parse_args(argv)

    seed_base = 42000 + (args.round - 2) * 42000
    samples_dir = args.samples or f"private/train-run/selfplay/round{args.round}"
    tasks_path = args.tasks or next((str(Path(samples_dir) / name)
                                     for name in (f"tasks-r{args.round}.tsv", "tasks.tsv")
                                     if (Path(samples_dir) / name).is_file()), None)
    if not tasks_path or not Path(tasks_path).is_file():
        raise SystemExit(f"任务表不在（{samples_dir}/tasks-r{args.round}.tsv 与 tasks.tsv 都缺）：没有配对来源")
    rows = read_tasks(tasks_path)
    if not rows:
        raise SystemExit(f"任务表是空的：{tasks_path}")
    slug_map = load_map(args.map)
    data = collect(samples_dir, rows, seed_base)
    summary = summarize(data, args.meta, slug_map, args.hsmonk, args.min_games)
    text = render(args.round, samples_dir, tasks_path, seed_base, args.min_games, data, summary)
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(text, encoding="utf-8", newline="\n")
    report = {"round": args.round, "samples_dir": samples_dir, "tasks": tasks_path, "seed_base": seed_base,
              "min_games": args.min_games, "meta": args.meta, "map": args.map, "hsmonk_dir": args.hsmonk,
              "files": data["files"], "local": data["local"], "seat_mismatch": data["seat_mismatch"],
              "short_files": data["short_files"],
              "entries": summary["entries"], "aggregate": summary["aggregate"], "verdict": summary["verdict"]}
    out.with_suffix(".json").write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding="utf-8", newline="\n")
    per = summary["verdict"]["per_archetype"]
    agg = summary["aggregate"]
    print(f"[hsmonk] round {args.round}：原型行 {len(summary['entries'])}（对照 {per['compared']}、"
          f"下沿达线 {per['passed']}），缺文件 {data['files']['missing']}、读不了 {data['files']['read_errors']}；"
          f"聚合约简 {agg.get('verdict')}；报告 {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
