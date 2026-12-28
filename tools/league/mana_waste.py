"""空费统计：读 .ls4 样本文件（solostone-samples/4），逐文件逐局算两座空费，落一份 solostone-mana-waste/1 的
manifest——训练侧 fit 的 --waste-manifest 按它给 flagged 局降权。
口径（与 tools/league/trace_metrics.py 的空费同源）：某座某局每次 END_TURN 决策时剩余法力>0 的数值求和；
任一座空费>threshold 的局 flagged，fit 时整局权重乘 --waste-factor（缺省 0.25）。

用法：python -I -B tools/league/mana_waste.py <ls4...> --out manifest.json --threshold 30 [--factor 0.25]
"""
from __future__ import annotations

import argparse
import json
import sys
import time
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))   # tools/：隔离模式（-I）下按文件位置进包

from league.train import samples as S   # noqa: E402   样本解码器（torch-free）：和 fit 同一条读路，不 import 引擎也不碰 torch

SCHEMA = "solostone-mana-waste/1"
END_TURN_KIND = 2        # PlayerTaskType.END_TURN（引擎 PlayerTask.cs 的枚举序）；样本动作行第 0 格存的是它加一
MANA_SLOT = 6            # Observation.cs ResourceRow：资源行第 6 格 = RemainingMana（0 起数）
MY_RESOURCE_ROW = 1      # 固定块第 1 行 = 我的资源（种类 14）——决定的观测是决策座位的视角
if S.FIXED_KINDS[MY_RESOURCE_ROW] != S.MY_RESOURCE_KIND:
    raise RuntimeError("the waste reader reads fixed row 1 as the my-resource row; Observation.FixedRows changed")


def chosen_actions(s: S.Samples) -> np.ndarray:
    """每个决定选中的动作行号（int64 [D]，-1 = 不知道选了什么）：普通决定取答案下标（换牌的位掩码答案不是
    动作下标，不算）；答案是访问次数（-2）的决定取访问最多的动作——访问全 0 是写侧回退的局，选中动作没有
    记录，跳过；没有答案（-1）的同样跳过。"""
    chosen = np.full(s.decisions, -1, dtype=np.int64)
    normal = (s.kind == 1) & (s.label >= 0) & (s.label < s.actions)
    chosen[normal] = s.label[normal]
    for d in np.nonzero(s.label == -2)[0]:
        row = s.visits[d]
        row = np.asarray(row) if row is not None else None
        if row is not None and len(row) and int(row.max()) > 0:
            chosen[d] = int(np.argmax(row))
    return chosen


def file_records(path, threshold: int, factor: float) -> tuple[list, np.ndarray]:
    """一份样本文件 → 每局一条 {game, seat1_waste, seat2_waste, flagged, factor}（按局在文件里的次序）
    和 [局, 2] 的双座空费表。END_TURN 的认定：选中动作行的第 0 格减一 == END_TURN_KIND。"""
    s = S.decode([str(path)])
    chosen = chosen_actions(s)
    waste = np.zeros((s.games, 2), dtype=np.int64)
    have = np.nonzero(chosen >= 0)[0]
    if len(have):
        kinds = s.anum[s.astart[have] + chosen[have], 0].astype(np.int64) - 1   # 动作行第 0 格 = 引擎种类 + 1
        ended = have[kinds == END_TURN_KIND]
        mana = s.num[s.start[ended] + MY_RESOURCE_ROW, MANA_SLOT].astype(np.int64)
        left = mana > 0                                   # 剩 0 法力收手不是空费
        np.add.at(waste, (s.game[ended][left], s.seat[ended][left] - 1), mana[left])
    records = []
    for k, (w1, w2) in enumerate(waste.tolist()):
        flagged = bool(w1 > threshold or w2 > threshold)
        records.append({"game": k, "seat1_waste": int(w1), "seat2_waste": int(w2),
                        "flagged": flagged, "factor": factor if flagged else 1.0})
    return records, waste


def _line(per_game: np.ndarray) -> str:
    """一行的空费读数：min / 中位 / max（per_game 是每局双座取大后的数）。"""
    if not len(per_game):
        return "no games"
    return f"waste min {int(per_game.min())} / median {float(np.median(per_game)):g} / max {int(per_game.max())}"


def build_manifest(paths, threshold: int, factor: float) -> dict:
    """几份文件 → manifest dict；每份文件打一行读数（games/flagged 和空费 min/median/max）。"""
    names = [Path(p).name for p in paths]
    if len(set(names)) != len(names):
        raise ValueError("the sample files hold duplicate names; the manifest keys by file name and would collide")
    files: dict = {}
    totals = {"games": 0, "flagged": 0}
    for path, name in zip(paths, names):
        records, waste = file_records(path, threshold, factor)
        flagged = sum(1 for record in records if record["flagged"])
        files[name] = {"games": len(records), "flagged": flagged, "records": records}
        totals["games"] += len(records)
        totals["flagged"] += flagged
        per_game = waste.max(axis=1) if len(records) else np.zeros(0, dtype=np.int64)
        print(f"{name}: {len(records)} games, {flagged} flagged; {_line(per_game)}", flush=True)
    return {"schema": SCHEMA,
            "stamp": time.strftime("%Y-%m-%d", time.gmtime()),
            "definition": "空费 = 该座该局每次 END_TURN 决策时剩余法力>0 的求和（口径同 tools/league/trace_metrics.py）；"
                          "seat1/seat2 任一座空费>threshold 的局 flagged，fit（--waste-manifest）把该局所有决策行权重乘 factor",
            "threshold": threshold, "factor": factor,
            "totals": {"files": len(paths), **totals},
            "files": files}


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="per-game wasted-mana manifest from .ls4 sample files")
    parser.add_argument("ls4", nargs="+", help="sample files (solostone-samples/4), read-only")
    parser.add_argument("--out", required=True, help="the manifest JSON to write")
    parser.add_argument("--threshold", type=int, default=30, help="flag a game when either seat's waste is above this (default 30)")
    parser.add_argument("--factor", type=float, default=0.25, help="the factor stamped on flagged games' records (default 0.25)")
    args = parser.parse_args(argv)
    if args.threshold < 0:
        parser.error(f"--threshold {args.threshold:d} is negative")
    if not 0.0 <= args.factor <= 1.0:
        parser.error(f"--factor {args.factor:g} is outside 0..1")
    paths = [Path(p) for p in args.ls4]
    missing = [str(p) for p in paths if not p.is_file()]
    if missing:
        raise FileNotFoundError(f"no such sample file(s): {', '.join(missing)}")
    manifest = build_manifest(paths, args.threshold, args.factor)
    out = Path(args.out)
    if str(out.parent):
        out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(manifest, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    totals = manifest["totals"]
    print(f"manifest {out} ({SCHEMA}, threshold {args.threshold}, factor {args.factor:g}):"
          f" {totals['files']} files, {totals['games']} games, {totals['flagged']} flagged", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
