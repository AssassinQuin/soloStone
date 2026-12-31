"""训练器的命令行：fit、evaluate、parity、export、winloss、bench 和它们的参数。"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import argparse
import importlib.util
import json
import math
import os
import sys
import time
from collections import defaultdict
from pathlib import Path

import numpy as np
import torch

try:
    # 官方进度条（负责人定的：训练日志用 tqdm 这类官方进度条，不手搓）。disable=False 常开：
    # 终端上是真进度条，重定向进日志文件时 tqdm 自己降级成定期的进度行——日志里也看得到训练在走。
    from tqdm import tqdm
except ImportError:  # requirements 里有 tqdm；没有它的环境退化为直通，不画条。
    class tqdm:  # noqa: SameName
        def __init__(self, iterable, **kwargs):
            self.it = iterable
        def __iter__(self):
            return iter(self.it)
        def set_postfix_str(self, *args, **kwargs):
            pass
        def close(self):
            pass
        def __enter__(self):
            return self
        def __exit__(self, *args):
            pass

from . import batches as B
from . import evaluation as E
from . import model as M
from . import samples as S
from . import winloss
from .batches import (HOLDOUT_FRACTION, brief, holdout_mask, iterate, loss_of, predict, prefetch, score, split_rule,
                      targets, training_cards, usable)
from .checkpoints import load_model, read_checkpoint, save_model
from .evaluation import (FixedWinRate, _num, acceptance, agreement_rows, card_names, damage_controls, evaluate_models,
                         line_stats, owner_sources, print_evaluation, seat_games)
from .heads import DEFAULT_WEIGHTS, HEAD_SETS, HEADS, OUTPUTS, head_set_arg, head_set_name
from .model import HAND_ROWS, INPUTS, Net, drop_identity, export

# ---- fit 的 GPU 节流（SOLOSTONE_GPU_CAP）------------------------------------------------------

GPU_CAP_ENV = "SOLOSTONE_GPU_CAP"   # 宿主负载上限（利用率百分比，负责人定的 80）：设了才节流，缺省不设
GPU_CAP_EVERY = 32                  # 每这么多训练步查一次利用率（optimiser.step() 之后）
GPU_CAP_POLL = 0.05                 # 超线后的重测间隔（秒）
GPU_CAP_ROUNDS = 20                 # 超线后最多重测这么多轮（20×50ms = 1s）就放行：节流不能把训练停住


def nvml_gpu_util_reader():
    """nvidia-smi 子进程读 0 号卡利用率（百分比 float）。不走 NVML 的 ctypes 直读：那台 GPU 宿主的 WDDM
    驱动映射上 nvmlDeviceGetHandleByIndex_v2 直接段错误（nvmlInit 都正常，影子 fit 实测
    SIGSEGV——进程级崩溃 try/except 拦不住），命令行是同一驱动信息的稳定口，lib.sh 的 host_load 也走它。
    命令不在/读失败抛异常，调用方降级成不节流。每次读都起新进程（每 32 步一次，~100ms，占比可忽略）；
    创建时先试读一次，命令不在当场抛。"""
    import subprocess

    def read() -> float:
        out = subprocess.run(
            ["nvidia-smi", "--query-gpu=utilization.gpu", "--format=csv,noheader,nounits"],
            capture_output=True, text=True, timeout=10, check=True)
        return float(out.stdout.split(",")[0].strip())

    read()  # 创建时先试读一次：nvidia-smi 不在/坏掉在这里抛，不拖到训练中途
    return read


class GpuCap:
    """fit 的 GPU 节流：SOLOSTONE_GPU_CAP=<百分比> 设了才生效（缺省 env 未设，from_env 回 None，训练一个字节
    不走这段）。每 GPU_CAP_EVERY 步读一次利用率，超线就 sleep GPU_CAP_POLL 重测，到 GPU_CAP_ROUNDS 轮放行
    （连续 1 秒都在线上说明负载是常驻的，等下一个检查点再说）；低于线立刻放行。读数失败：打一行警告后整个
    对象作废（dead），训练照常不再节流——节流是宿主的礼貌，不是训练的前提。read/sleep 是注入的：测试用假的，
    不依赖真 GPU。"""

    def __init__(self, cap: float, read, sleep=time.sleep, say=print):
        self.cap, self.read, self.sleep, self.say = float(cap), read, sleep, say
        self.dead = False

    @classmethod
    def from_env(cls, env: dict | None = None, reader=nvml_gpu_util_reader):
        """env 未设 → None（零开销）。设了但不是 (0, 100] 里的数、或 NVML 不可用：也回 None，各打一行警告——
        节流开不起来就让 fit 照跑，不响亮报错拦训练。env 参数是给测试的（不碰真环境变量）。"""
        text = str(os.environ.get(GPU_CAP_ENV, "") if env is None else env.get(GPU_CAP_ENV, "")).strip()
        if not text:
            return None
        try:
            cap = float(text)
        except ValueError:
            print(f"warning: {GPU_CAP_ENV}={text!r} is not a number; fit runs unthrottled", flush=True)
            return None
        if not 0.0 < cap <= 100.0:
            print(f"warning: {GPU_CAP_ENV}={text!r} is outside (0, 100]; fit runs unthrottled", flush=True)
            return None
        try:
            read = reader()
        except Exception as error:                  # noqa: BLE001 — NVML 开不起来就降级，不拦训练
            print(f"warning: {GPU_CAP_ENV}={cap:g} but NVML is not available ({error}); fit runs unthrottled", flush=True)
            return None
        return cls(cap, read)

    def wait(self, step: int) -> None:
        """第 step 步之后的检查（只有 GPU_CAP_EVERY 的倍数步真的读）：超线睡、到轮数放行、坏读数降级一次。"""
        if self.dead or step % GPU_CAP_EVERY:
            return
        for _ in range(GPU_CAP_ROUNDS):
            try:
                util = float(self.read())
            except Exception as error:              # noqa: BLE001 — 读数失败=不节流，只警告一次
                self.dead = True
                self.say(f"warning: the GPU utilisation read failed ({error}); fit continues unthrottled")
                return
            if util <= self.cap:
                return
            self.sleep(GPU_CAP_POLL)


# ---- 命令 -----------------------------------------------------------------------------------

def evaluate(args) -> int:
    """评估表：留出的种子（切分规则从检查点读，几个模型不一致就报错）、几个模型并排。"""
    device = torch.device(args.device)
    paths = [Path(path) for path in args.models]
    checkpoints = [read_checkpoint(path) for path in paths]
    rules = {(c["split"].get("rule", "mod"), c["split"]["mod"], c["split"]["below"]) for c in checkpoints if c.get("split")}
    if len(rules) > 1:
        raise ValueError(f"the checkpoints were fitted on different holdout splits: {sorted(rules)}; the table would compare different decisions")
    rule, mod, below = rules.pop() if rules else ("hash", *split_rule(HOLDOUT_FRACTION))
    s = S.load(S.files_in(Path(args.samples)), seats=[int(x) for x in args.seats] if args.seats else None)
    kinds = s.row_kinds()
    hold_game = holdout_mask(s.seed, mod, below, rule=rule)
    strict = getattr(args, "strict_admission", False) or any(
        ((c.get("fit") or {}).get("admission") or {}).get("mode") == "strict" for c in checkpoints)
    _, idx, admitted, admission = B.sample_partition(s, hold_game, strict=strict)
    train_game = ~hold_game & admitted
    held_game = hold_game & admitted
    if admission is not None and not len(idx):
        raise ValueError(f"strict admission left no held-out decisions: {json.dumps(admission)}")
    routes = next((S.Routes.from_json(c["route"], s.vocab) for c in checkpoints if c.get("route")), None)
    t = targets(s, routes)
    names = card_names(args.names)
    base = FixedWinRate(s, np.flatnonzero(train_game))(s, idx)
    controls = damage_controls(s, kinds, idx)
    labels, seen_labels = [], {}
    for path in paths:
        label = seen_labels.get(path.stem, 0)
        seen_labels[path.stem] = label + 1
        labels.append(path.stem if label == 0 else f"{path.stem}~{label}")
    models = [{"label": label, "head_set": c.get("head_set", "?"), "model": load_model(path, device, card_ids=s.vocab, arch_names=s.arch_names)}
              for label, path, c in zip(labels, paths, checkpoints)]
    result = evaluate_models(s, kinds, idx, t, base, controls, models, device, routes, names)
    held_records = np.flatnonzero(held_game)
    if admission is not None:
        result["admission"] = admission
        print(f"admission: {json.dumps(admission)}", flush=True)
    result["held out"] = {"seeds": int(len(np.unique(s.seed[held_records]))), "records": int(len(held_records)),
                          "decisions": int(len(idx)), "train seeds": int(len(np.unique(s.seed[train_game]))),
                          "train records": int(train_game.sum())}
    result["split"] = {"mod": mod, "below": below, "rule": rule, "from checkpoints": any(c.get("split") for c in checkpoints)}
    fits = np.zeros(s.decisions, dtype=bool)
    fits[idx] = True
    result["dropped"] = {"over 512 actions": int((held_game[s.game] & ~fits & (s.action_lengths() > B.ACTION_ROWS)).sum()),
                         "over 171 rows": int((held_game[s.game] & (s.lengths() > B.STATE_ROWS)).sum())}
    result["line"] = {f"seat {seat}": line_stats(s, np.intersect1d(held_records, seat_games(s, int(seat))), int(seat)) for seat in np.unique(s.seat)}
    result["acceptance"] = acceptance(result)
    result["samples"] = s.tag
    print_evaluation(result)
    # 负责人真实对局的文件（tag 带 owner-replay，ReplaySamples 转出来的）单独一行吻合率：模型的镜子是负责人，
    # 不是模拟器里的老师。没有这样的文件就不出这一行。
    owners = owner_sources(s.tag)
    if owners:
        owner_idx = idx[np.isin(s.source[s.game[idx]], owners)]
        if len(owner_idx):
            agreed = {label: agreement_rows(predict(entry["model"], s, kinds, owner_idx, device, t=t)["logits"], s, owner_idx, s.label[owner_idx] >= 0)
                      for label, entry in zip(labels, models) if "logits" in entry["model"].output_names}
            result["owner agreement"] = agreed
            for label, row in agreed.items():
                print(f"负责人吻合率 {label} {_num(row['agreement'], 3)}（{row['decisions']} 个决定）")
    out = Path(args.out) if args.out else paths[0].with_suffix(".table.json")
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(result, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"table written to {out}")
    print("RESULT " + json.dumps(result, ensure_ascii=False))
    return 0

# ---- fit ------------------------------------------------------------------------------------

# 选型口径表（--select）：留出读数的键 + 方向（Brier 越低越好，agreement 越高越好）。
SELECT = {"pooled": ("brier", False), "within": ("brier_within", False), "agreement": ("agreement", True)}
SELECT_NAME = {"pooled": "Brier", "within": "within-matchup Brier", "agreement": "behavior agreement"}


def improved(result, best, key: str, higher: bool = False) -> bool:
    """早停与 best 的比较式，三个口径（--select）共用一处：没有上一轮就收；Brier 口径比上一轮小 1e-6 以上、
    agreement 口径比上一轮大 1e-6 以上才算进步（浮点噪声不算）。"""
    if best is None:
        return True
    return result[key] > best[key] + 1e-6 if higher else result[key] < best[key] - 1e-6


def routes_line(routes: S.Routes, carried: bool = False) -> str:
    """路线聚类的读数：每副牌表聚了几局、各类几局、特征卡几张、组内离散曲线和它的拐点。
    carried：中心是从 --init 的检查点带过来的（这些数是当时拟合时的），新出现的牌表才是这次聚的。"""
    parts = [f"routes: {routes.classes} classes (model.ROUTE_CLASSES), "
             + ("centres carried from --init for the decks it already knew, fitted on the training seeds' won records only for new decks"
                if carried else "fitted on the training seeds' won records only")]
    for key in routes.keys:
        deck = routes.decks[key]
        curve = deck["spread"]
        parts.append(f"{key}: {deck['games']} won training records, class sizes {deck['sizes']}, {len(deck['cards'])} feature cards,"
                     f" within-cluster share for 1..{len(curve)} classes {' '.join(f'{share:.3f}' for share in curve)}"
                     f" (knee at {S.knee(curve)})")
    return "; ".join(parts)

def fit(args) -> int:
    device = torch.device(args.device)
    if device.type == "cuda":       # TF32 是 fit 的开关：矩阵乘用 10 位的尾数，损失照旧是单精度；对拍（parity）不用它
        torch.backends.cuda.matmul.allow_tf32 = bool(args.tf32)
        torch.backends.cudnn.allow_tf32 = bool(args.tf32)
        torch.set_float32_matmul_precision("high" if args.tf32 else "highest")
    tf32 = bool(args.tf32) and device.type == "cuda"
    started = time.time()
    paths = S.files_in(Path(args.samples)) + [p for e in (args.extra or []) for p in S.files_in(Path(e))]
    s = S.load(paths, seats=[int(x) for x in args.seats] if args.seats else None)
    kinds = s.row_kinds()
    mod, below = split_rule(args.holdout_frac)
    # 纯参数的范围校验放在数据检查之前：空留出这类数据问题不该抢在参数错前面报错。
    if not 0.0 <= args.identity_dropout <= 1.0:
        raise ValueError(f"--identity-dropout {args.identity_dropout:g} is outside [0, 1]")
    if not 0.0 <= args.value_lambda <= 1.0:
        raise ValueError(f"--value-lambda {args.value_lambda:g} is outside [0, 1]")
    hold_game = holdout_mask(s.seed, mod, below, rule="hash")   # 连号种子×奇偶先手：mod 直切留出会单边
    train_idx, hold_idx, admitted, admission = B.sample_partition(s, hold_game, strict=getattr(args, "strict_admission", False))
    if admission is not None:
        print(f"admission: {json.dumps(admission)}", flush=True)
    train_won = np.flatnonzero(s.won() & ~hold_game & admitted)
    heads = tuple(args.heads)
    weights = {**DEFAULT_WEIGHTS, **args.weights}
    trained = tuple(head for head in HEADS if head in heads and weights.get(head, 0) > 0)
    need = "policy" if args.select == "agreement" else "value"
    if need not in trained:
        raise ValueError(f"the head set has no {need} head to fit: the holdout {args.select} reading is the stop rule")
    if not len(train_idx) or not len(hold_idx):
        raise ValueError(f"nothing to {'train on' if not len(train_idx) else 'hold out'}: {len(train_idx)} training decisions,"
                         f" {len(hold_idx)} held-out; check --holdout-frac and the seeds")
    dim, layers, attention = M.SIZES[args.size]
    init = read_checkpoint(Path(args.init)) if args.init else None
    if init is not None and (init["dim"], init["layers"], init["heads"]) != (dim, layers, attention):
        raise ValueError(f"--size {args.size} is {(dim, layers, attention)} but --init {args.init} was fitted at "
                         f"{(init['dim'], init['layers'], init['heads'])}; pass the matching --size")
    if init is not None and init.get("route"):
        routes = S.Routes.from_json(init["route"], s.vocab).extended(s, train_won, args.seed)
    else:
        routes = S.Routes.fit(s, train_won, M.ROUTE_CLASSES, seed=args.seed)
    # 价值目标的 λ 混合（--value-lambda，缺省 1.0）：1.0 时 targets 不建混合目标，训练一个数字不变。
    t = targets(s, routes, value_lambda=args.value_lambda)
    sample_w, weights_note = None, None
    weighted_idx = train_idx if admission is not None else None
    weighted_count = s.decisions if weighted_idx is None else len(weighted_idx)
    if args.unimplemented_weight != 1.0:
        if not 0.0 <= args.unimplemented_weight <= 1.0:
            raise ValueError(f"--unimplemented-weight {args.unimplemented_weight:g} is outside 0..1")
        dump = Path(args.implemented_dump) if args.implemented_dump else None
        sample_w = B.sample_weights(s, args.unimplemented_weight, dump, idx=weighted_idx)
        weights_note = {"weight": args.unimplemented_weight, "dump": str(dump if dump is not None else B.dump_default()),
                        "decisions lowered": int((sample_w != 1.0).sum())}
        print(f"sample weights: {weights_note['decisions lowered']} of {weighted_count} decisions lowered to"
              f" {args.unimplemented_weight:g} (their action rows carry an unimplemented card; dump {weights_note['dump']});"
              f" the rest keep weight 1", flush=True)
    elif admission is None:
        # 降权关着也要看得见敞口：这批样本里有多少决定带着未实现卡（dump 不在就明说查不了）。
        exposed = B.unimplemented_exposure(s, Path(args.implemented_dump) if args.implemented_dump else None)
        if exposed is None:
            print("admission: the implemented dump is missing; the unimplemented-card exposure is unknown"
                  " (rebuild it to measure it)", flush=True)
        elif exposed:
            print(f"admission: {exposed} of {s.decisions} decisions carry an unimplemented card in their action rows"
                  " and are trained at full weight; pass --unimplemented-weight to lower them", flush=True)
    if args.unfinished_weight != 1.0:
        if not 0.0 <= args.unfinished_weight <= 1.0:
            raise ValueError(f"--unfinished-weight {args.unfinished_weight:g} is outside 0..1")
        unfinished = B.unfinished_weights(s, args.unfinished_weight)
        lowered = (unfinished != 1.0) & admitted[s.game]
        print(f"unfinished weights: {int(np.unique(s.game[lowered]).size)} of {s.games} records never finished;"
              f" their {int(lowered.sum())} decisions lowered to {args.unfinished_weight:g}, composed with"
              f" {'earlier factors' if sample_w is not None else 'no other factor'} by multiplication", flush=True)
        sample_w = B.merge_weights(sample_w, unfinished)
    crit_alpha = float(args.criticality_weight)
    if crit_alpha != 0.0:                     # 缺省 0：整段跳过，不给权重数组，训练一个数字都不变
        if crit_alpha < 0.0:
            raise ValueError(f"--criticality-weight {crit_alpha:g} is negative")
        crit_w = B.criticality_weights(s, crit_alpha, idx=weighted_idx)
        sample_w = B.merge_weights(sample_w, crit_w)
        print(f"criticality weights: alpha {crit_alpha:g}, {int((crit_w != 1.0).sum())} of {weighted_count} decisions"
              f" carry a non-zero criticality, composed with"
              f" {'the unimplemented-weight factor' if weights_note else 'no other factor'} by multiplication", flush=True)
    waste_note = None
    if args.waste_manifest:                   # 缺省 None：整段跳过，不给权重数组，训练一个数字不变
        waste_factor = float(args.waste_factor)
        if not 0.0 <= waste_factor <= 1.0:
            raise ValueError(f"--waste-factor {waste_factor:g} is outside 0..1")
        names = [Path(p).name for p in paths]
        if len(set(names)) != len(names):
            raise ValueError("the sample files hold duplicate names; a waste manifest keys by file name and would match both")
        manifest = json.loads(Path(args.waste_manifest).read_text(encoding="utf-8"))
        waste_w = B.waste_weights(s, names, manifest, waste_factor)
        if waste_w is not None:
            lowered = waste_w != 1.0
            if weighted_idx is not None:
                lowered &= admitted[s.game] & ~hold_game[s.game]
            waste_note = {"manifest": args.waste_manifest, "factor": waste_factor,
                          "games lowered": int(np.unique(s.game[lowered]).size), "decisions lowered": int(lowered.sum())}
            print(f"waste weights: {waste_note['games lowered']} of {s.games} records flagged by {args.waste_manifest}"
                  f" (wasted mana above the manifest's threshold), their {waste_note['decisions lowered']} decisions"
                  f" lowered to {waste_factor:g}, composed with"
                  f" {'earlier factors' if weights_note else 'no other factor'} by multiplication", flush=True)
        else:
            waste_note = {"manifest": args.waste_manifest, "factor": waste_factor, "games lowered": 0, "decisions lowered": 0}
            print(f"waste weights: {args.waste_manifest} flags no game in this sample set; no decision changes weight", flush=True)
        sample_w = B.merge_weights(sample_w, waste_w)
    print(f"samples: {s.decisions} decisions in {s.games} records from {len(paths)} files ({len(train_idx)} decisions to train on,"
          f" {len(hold_idx)} held out of {int((hold_game & admitted).sum())} records;"
          f" {len(train_idx) + len(hold_idx)} of {s.decisions} fit the network);"
          f" vocabulary {len(s.vocab)} cards, {len(s.arch_names)} archetypes; holdout rule: splitmix64(seed) mod {mod} < {below};"
          f" loaded and labelled in {time.time() - started:.1f} s", flush=True)
    print(routes_line(routes, carried=init is not None and bool(init.get("route"))), flush=True)
    torch.manual_seed(args.seed)
    # 迁移探针的一小批留出决定（--init 才有）：旧标量 value 尾层改形状装进分布头后，新旧 value 在它上面对比
    # （checkpoints.load_model 的校验闸），超线走降级；走了哪条路在下面的模型行明记出来。
    probe = B.Batch(s, kinds, hold_idx[:min(32, len(hold_idx))], device, t).tensors if init is not None else None
    # 校准批：训练侧的前 512 个决定（不碰留出批——探针的复核必须独立）。γ 缩放映射够不到收留线时，尾层在这批上
    # 以旧头输出为目标做小规模校准，探针复核过线才收。
    calibrate = B.Batch(s, kinds, train_idx[:512], device, t).tensors if init is not None else None
    model = (load_model(Path(args.init), device, card_ids=s.vocab, arch_names=s.arch_names, heads=trained,
                        probe=probe, value_bins=M.VALUE_BINS, gamma=args.value_gamma, calibrate=calibrate) if init is not None else
             Net(len(s.vocab), dim=dim, heads=attention, layers=layers, decks=max(1, len(s.arch_names)), head_set=trained).to(device))
    # 分布头的损失旗标只在 fit 里开着（forward 多回 value_logits 给交叉熵）；predict/score/export/parity 都缺省关。
    model.loss_mode = model.value_bins > 1
    value_init = getattr(model, "value_init", None)
    model.identity_dropout = float(args.identity_dropout)
    model.mark_seen(training_cards(s, train_idx))
    decay, free = model.decay_parameters()
    optimiser = torch.optim.AdamW([{"params": decay, "weight_decay": args.decay}, {"params": free, "weight_decay": 0.0}], lr=args.lr)
    per_epoch = math.ceil(len(train_idx) / args.batch)
    schedule = torch.optim.lr_scheduler.CosineAnnealingLR(optimiser, per_epoch * args.epochs)
    value_line = (f"; value head two-hot ({model.value_bins} bins, cross-entropy loss)" if model.value_bins > 1
                  else "; value head scalar (BCE loss)")
    if args.value_lambda != 1.0:               # 缺省 1.0 不改这一行：缺省旗标下的 fit 日志逐字不变
        value_line += (f"; value target mixed at λ {args.value_lambda:g} ({args.value_lambda:g} terminal two-hot"
                       f" + {1.0 - args.value_lambda:g} search root)" if model.value_bins > 1
                      else "; value target λ ignored (the scalar head has no target distribution)")
    print(f"model: size {args.size}, {sum(parameter.numel() for parameter in model.parameters()):,} parameters on {device};"
          f" heads {', '.join(trained)} (weights {', '.join(f'{head} {weights[head]:g}' for head in trained)});"
          f" {int(model.seen.sum())} cards seen; {float((s.label[train_idx] >= 0).mean()):.1%} of the training decisions carry an answer,"
          f" {int(t.has_roll[train_idx].sum())} carry rollout labels, {int(t.has_route[train_idx].sum())} are in won games with a route class,"
          f" {int(t.has_belief[train_idx].sum())} carry a belief target; {per_epoch} steps per epoch of batch {args.batch};"
          f" AdamW lr {args.lr:g} on a cosine schedule, weight decay {args.decay:g} (0 on the two embedding tables), clip {args.clip};"
          f" stops when the held-out {SELECT_NAME[args.select]} has not improved"
          f" for {args.patience} epochs (selection {args.select}); identity dropout {args.identity_dropout:g}"
          + value_line
          + (f"; continuing from {args.init}" if init is not None else ""), flush=True)
    if value_init is not None:                     # fit 日志明记 value 头的装载走了哪条路（迁移的校验闸 / 降级）
        path, delta = value_init["path"], value_init.get("mean_abs_delta")
        if path == "migrated":
            print(f"value head warm start: the scalar tail was migrated to {model.value_bins} bins (gamma {value_init['gamma']:g});"
                  f" probe mean |delta value| {delta:.4f} < {M.VALUE_PROBE_TOL:g} — accepted", flush=True)
        elif path == "calibrated":
            print(f"value head warm start: the gamma migration missed the gate (mean |delta value| {delta:.4f});"
                  f" the tail was calibrated on a train-side batch against the old head's outputs;"
                  f" probe mean |delta value| {delta:.4f} < {M.VALUE_PROBE_TOL:g} — accepted", flush=True)
        elif path == "downgraded":
            print(f"value head warm start: the migration probe failed (mean |delta value| {delta:.4f} >= {M.VALUE_PROBE_TOL:g});"
                  f" downgraded to backbone only, the value tail is zero-initialised (E = 0.5 everywhere)", flush=True)
    bucketing = (f" ({B.BUCKET_BATCHES} batches to a chunk, bands of {B.BUCKET_ROWS} state rows and of action rows by powers of two,"
                 " mulligan decisions spread over every batch, the batch order shuffled)") if args.buckets else ""
    gpu_cap = GpuCap.from_env()                # SOLOSTONE_GPU_CAP 设了才节流；缺省 None、完全不走这段
    print(f"sampling: batches {'length-bucketed' if args.buckets else 'in the shuffled order'}{bucketing}; TF32 {'on' if tf32 else 'off'};"
          f" prefetch {'on' if args.prefetch else 'off'};"
          f" samples {'memory-mapped from ' + s.cache if s.cache else 'decoded into memory'}"
          + (f"; gpu cap: throttle above {gpu_cap.cap:g}% (checked every {GPU_CAP_EVERY} steps)" if gpu_cap else "; gpu cap off"),
          flush=True)
    select_key, select_higher = SELECT[args.select]     # 早停与 best 一起换口径（--select）
    best, best_state, best_epoch, stale, history = None, None, 0, 0, []
    epochs_bar = tqdm(range(1, args.epochs + 1), desc="fit", unit="epoch", disable=False, mininterval=2.0)
    for epoch in epochs_bar:
        model.train()
        order = np.random.default_rng(args.seed + epoch).permutation(train_idx)
        totals, parts, clock, steps = 0.0, defaultdict(float), time.time(), 0
        source = iterate(s, kinds, order, args.batch, device, t, bucket=args.buckets, seed=[args.seed, epoch],
                         weights=sample_w)
        # 预取开着时这一步的损失推迟到下一步开头再 .item()：主线程不用等这一步的 GPU 算完就能排下一步的核，GPU 不空等
        # 主线程发指令；读到的数和当场读一模一样。预取关着就和以前一样当场读。
        late, pending = bool(args.prefetch), None
        with tqdm(prefetch(source, device, B.PREFETCH_DEPTH if args.prefetch else 0), total=per_epoch,
                  desc=f"epoch {epoch}/{args.epochs}", unit="batch", leave=False, disable=False,
                  mininterval=2.0) as batches_bar:
            for steps, batch in enumerate(batches_bar, 1):
                if pending is not None:
                    totals += pending[0].item()
                    for key, value in pending[1].items():
                        parts[key] += value.item()
                if model.identity_dropout > 0:
                    # 身份 dropout：摘了候选行的决定没有信念目标（候选行全作废，信念头无从输出），不进信念的损失。
                    opponent, own = model.identity_masks(len(batch.idx), device)
                    batch.tensors = drop_identity(batch.tensors, opponent, own)
                    batch.has_belief = batch.has_belief & ~opponent.squeeze(1)
                loss, each = loss_of(model, batch, weights, numbers=not late)
                optimiser.zero_grad()
                loss.backward()
                torch.nn.utils.clip_grad_norm_(model.parameters(), args.clip)
                optimiser.step()
                schedule.step()
                if gpu_cap is not None:
                    gpu_cap.wait(steps)            # 宿主负载上限：超线就睡，NVML 不可用自己降级
                if late:
                    pending = (loss.detach(), each)
                else:
                    totals += loss.item()
                    for key, value in each.items():
                        parts[key] += value
                if steps % 16 == 0:
                    batches_bar.set_postfix_str(f"loss {totals / steps:.4f}")
        if pending is not None:
            totals += pending[0].item()
            for key, value in pending[1].items():
                parts[key] += value.item()
        trained_for = time.time() - clock
        model.eval()
        result = score(model, s, kinds, hold_idx, device, t=t)
        result.update(epoch=epoch, **{"train loss": totals / max(1, steps), "train losses": {key: value / max(1, steps) for key, value in parts.items()},
                                      "train seconds": round(trained_for, 1), "evaluate seconds": round(time.time() - clock - trained_for, 1),
                                      "lr": schedule.get_last_lr()[0]})
        history.append(result)
        print(f"epoch {epoch}/{args.epochs}: loss {result['train loss']:.4f}"
              f" ({', '.join(f'{key} {value:.4f}' for key, value in result['train losses'].items())}); held out: {brief(result)};"
              f" {result['train seconds']} s train, {result['evaluate seconds']} s evaluate", flush=True)
        epochs_bar.set_postfix_str(f"loss {result['train loss']:.4f}, held out {brief(result)}")
        if improved(result, best, select_key, select_higher):
            best, best_epoch, stale = result, epoch, 0
            best_state = {key: value.detach().cpu().clone() for key, value in model.state_dict().items()}
        else:
            stale += 1
            if stale >= args.patience:
                print(f"stopped early: the held-out {SELECT_NAME[args.select]} has not improved for {stale} epochs"
                      f" (best {best[select_key]:.4f} at epoch {best_epoch})", flush=True)
                break
    model.load_state_dict(best_state)
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    routes_json = routes.to_json(s.vocab)
    cache = s.cache
    if cache is not None:                         # 缓存目录记相对当前目录的（和 --samples 的记法一样）；跨盘符的没有相对路径，照实
        try:
            cache = os.path.relpath(cache)
        except ValueError:
            pass
    fit_record = {"epochs run": len(history), "best epoch": best_epoch, "best held-out brier": best["brier"], "stopped early": stale >= args.patience,
                  "held-out result": best, "history": history, "seconds": round(time.time() - started, 1),
                  "size": args.size, "lr": args.lr, "batch": args.batch, "weight decay": args.decay, "clip": args.clip,
                  "patience": args.patience, "epoch cap": args.epochs, "seed": args.seed, "init": args.init,
                  "buckets": bool(args.buckets), "tf32": tf32, "prefetch": bool(args.prefetch), "cache": cache,
                  "identity dropout": float(args.identity_dropout), "sample weights": weights_note,
                  "criticality alpha": float(args.criticality_weight), "waste weights": waste_note,
                  "value_lambda": float(args.value_lambda), "select": args.select,
                  "value_bins": int(model.value_bins), "value_gamma": (value_init or {}).get("gamma"),
                  "value init": value_init}
    if admission is not None:
        fit_record["admission"] = admission
    data = {"files": len(paths), "samples": str(args.samples), "extra": args.extra, "records": s.games, "decisions": s.decisions,
            "trained decisions": len(train_idx), "held-out decisions": len(hold_idx)}
    save_model(model, out.with_suffix(".pt"), s.vocab, s.arch_names, split={"mod": mod, "below": below, "fraction": below / mod, "rule": "hash"},
               route=routes_json, weights={head: weights[head] for head in trained}, fit=fit_record, data=data)
    if importlib.util.find_spec("onnx") is None:      # 系统的 Python 没有 onnx：检查点照常存，导出要在训练用的虚拟环境里做
        exported = None
        print(f"onnx is not installed in this Python: {out.with_suffix('.onnx')} was not written (the checkpoint was);"
              " export it with the training venv", flush=True)
    else:
        export(model, out.with_suffix(".onnx"), card_vocab=s.vocab, arch_vocab=s.arch_names,
               metadata={"route_centres": json.dumps(routes_json, ensure_ascii=False)})
        exported = str(out.with_suffix(".onnx"))
    names = card_names()
    summary = {"model": str(out), "onnx": exported, "checkpoint": str(out.with_suffix(".pt")), "size": args.size,
               "heads": list(trained), "outputs": list(model.output_names), "split": {"mod": mod, "below": below, "rule": "hash"}, "data": data,
               "routes": {key: routes.representatives(s.vocab)[key] for key in routes.keys}, "fit": fit_record}
    out.with_suffix(".json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"wrote {out.with_suffix('.pt')}, {exported or 'no .onnx (onnx missing)'} and {out.with_suffix('.json')}; best held-out brier {best['brier']:.4f}"
          f" (select {args.select}) at epoch {best_epoch} of {len(history)}; {time.time() - started:.1f} s", flush=True)
    print(f"fit exports in the samples' vocabulary ({len(s.vocab):,} cards); for the engine's current one align it by card ID:"
          f" python -I -B tools/train_league.py export --model {out.with_suffix('.pt')} --card-vocab <the engine's card ids, one a line>"
          f" --arch-vocab <its archetype names, one a line> --out <prefix>", flush=True)
    print("RESULT " + json.dumps(summary, ensure_ascii=False))
    return 0

# ---- export ---------------------------------------------------------------------------------

def export_aligned(args) -> int:
    """export 命令：把检查点对齐到给定的卡牌词表和原型词表（引擎现在的），写给模拟器用的三个文件。训练照旧在样本自己的
    词表上（状态行是按它编码的）；引擎的词表换了（皮肤英雄、皮肤技能、硬币这些别名并成了一张卡，又添了新卡）以后，模拟器
    装不下按样本词表导出的 ONNX（NeuralPolicy.Session 核对元数据里的词表），所以要按卡牌 ID 再对齐一遍（load_model）：
    两边都有的行是训过的那些，一位不差；词表里新来的行是网络自己的初值、seen 是 0；检查点有而词表没有的行丢掉，只数个数。
    原型按名字同理。路线聚类和类数按卡牌 ID 原样带着：词表里没有聚类点名叫的卡也不碍事（那一列的特征恒是 0，读作没见过），
    只在账里点出来。
    写 <out>.onnx（和 fit 导出的是同一张图；元数据 card_vocab / arch_vocab 就是这两个文件的内容）、<out>.pt（对齐后的检查点：
    parity、evaluate、下一轮的 --init 直接读）、<out>.json（对账：带过来多少、新来多少、丢掉多少，新来的和丢掉的 ID 都列出来）。
    这个 Python 里没有 onnx 时后两个照写、回 2：ONNX 要用训练的虚拟环境导。"""
    device = torch.device(args.device)
    cards, archs = read_vocab(args.card_vocab), read_vocab(args.arch_vocab)
    for what, names in (("card vocabulary", cards), ("archetype vocabulary", archs)):
        repeated = sorted({name for name in names if names.count(name) > 1})
        if repeated:
            raise ValueError(f"{what} names {', '.join(repeated)} twice; every line is one row of the model at the engine's index")
    if not cards:
        raise ValueError(f"{args.card_vocab}: the card vocabulary is empty")
    source = Path(args.model)
    saved = read_checkpoint(source)
    if saved.get("arch_names") is None:
        raise ValueError(f"{source}: the checkpoint names no archetypes; its deck table cannot be aligned by name")
    torch.manual_seed(args.seed)          # 新来的行是网络的初值：种子定了，同一份检查点、同一份词表导出的一模一样
    model = load_model(source, device, card_ids=cards, arch_names=archs)
    fresh = [card for card in cards if card not in set(saved["card_ids"])]
    fresh_arch = [name for name in archs if name not in set(saved["arch_names"])]
    route = saved.get("route")
    feature = sorted({card for deck in route["decks"].values() for card in deck["cards"]}) if route else []
    account = {
        "source": str(source), "seed": args.seed,
        "cards": {"total": len(cards), "carried": len(cards) - len(fresh), "fresh": len(fresh), "dropped": len(model.carried),
                  "fresh ids": fresh, "dropped ids": list(model.carried)},
        "archetypes": {"total": len(archs), "carried": len(archs) - len(fresh_arch), "fresh": len(fresh_arch),
                       "dropped": len(model.carried_arch), "fresh names": fresh_arch, "dropped names": list(model.carried_arch)},
        "route": {"classes": route["classes"] if route else 0, "feature cards": len(feature),
                  "feature cards missing": [card for card in feature if card not in set(cards)]}}
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    exported = None
    if importlib.util.find_spec("onnx") is None:
        print(f"onnx is not installed in this Python: {out.with_suffix('.onnx')} was not written (the aligned checkpoint and its account"
              f" were); export it with the training venv", flush=True)
    else:
        export(model, out.with_suffix(".onnx"), card_vocab=cards, arch_vocab=archs,
               metadata={"route_centres": json.dumps(route, ensure_ascii=False)} if route else None)
        exported = str(out.with_suffix(".onnx"))
    save_model(model, out.with_suffix(".pt"), cards, archs, **{key: saved[key] for key in ("split", "route", "weights", "fit") if key in saved},
               export=account)
    summary = {"model": str(out), "source": str(source), "onnx": exported, "checkpoint": str(out.with_suffix(".pt")),
               "card vocab": str(args.card_vocab), "arch vocab": str(args.arch_vocab), **account,
               "head_set": head_set_name(model.heads), "outputs": list(model.output_names)}
    out.with_suffix(".json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    missing = len(account["route"]["feature cards missing"])
    print(f"export: {len(cards):,} cards ({account['cards']['carried']:,} carried, {len(fresh)} fresh, {len(model.carried)} dropped);"
          f" {len(archs)} archetypes ({account['archetypes']['carried']} carried, {len(fresh_arch)} fresh, {len(model.carried_arch)} dropped);"
          f" route {account['route']['classes']} classes on {len(feature)} feature cards ({missing} not in this vocabulary);"
          f" heads {summary['head_set']}; wrote {exported or 'no .onnx (onnx missing)'}, {out.with_suffix('.pt')} and {out.with_suffix('.json')}",
          flush=True)
    print("RESULT " + json.dumps(summary, ensure_ascii=False))
    return 0 if exported else 2

# ---- parity ---------------------------------------------------------------------------------

DUMP_OUTPUTS = ("logits", "value", "win_now", "lose_soon", "keep", "belief", "route")


def dump_batch(record: dict) -> dict:
    """模拟器 --dump-model 写的一行（C# 的键名：Card、Card2、Deck、Num、Hand、Mine、Theirs、Counts 是状态行，
    ActionCard、ActionCard2、ActionNum 是动作张量，DeckProfiles、DeckValid 是卡组画像）摆成网络的 13 个输入
    （状态行补到 171、动作行补到 512）。补的空行照模拟器的摆法：没有卡是 -1、种类 0；候选行没有原型时 valid 也是 0。"""
    hand, mine, theirs, counts = (record[key] for key in ("Hand", "Mine", "Theirs", "Counts"))
    actions = len(record["ActionCard"])
    n = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
    if len(record["Card"]) != n:
        raise ValueError(f"the record holds {len(record['Card'])} state rows, its head says {n}")
    card, card2 = np.full((1, B.STATE_ROWS), -1, dtype=np.int64), np.full((1, B.STATE_ROWS), -1, dtype=np.int64)
    deck = np.full((1, B.STATE_ROWS), -1, dtype=np.int64)
    num = np.zeros((1, B.STATE_ROWS, S.WIDTH), dtype=np.float32)
    kind = np.zeros((1, B.STATE_ROWS), dtype=np.int64)
    valid = np.zeros((1, B.STATE_ROWS), dtype=np.float32)
    a_card, a_card2 = np.full((1, B.ACTION_ROWS), -1, dtype=np.int64), np.full((1, B.ACTION_ROWS), -1, dtype=np.int64)
    a_num = np.zeros((1, B.ACTION_ROWS, S.WIDTH), dtype=np.float32)
    a_valid, action = np.zeros((1, B.ACTION_ROWS), dtype=np.float32), np.zeros((1, B.ACTION_ROWS), dtype=np.float32)
    card[0, :n], card2[0, :n], deck[0, :n] = record["Card"], record["Card2"], record["Deck"]
    num[0, :n] = np.array(record["Num"], dtype=np.float32).reshape(n, S.WIDTH)
    kind[0, :n] = S.row_kinds(np.arange(n), hand, mine, theirs, counts)
    valid[0, :n] = 1
    valid[0, :n][(kind[0, :n] == S.CANDIDATE_KIND) & (deck[0, :n] < 0)] = 0
    if actions:
        a_card[0, :actions], a_card2[0, :actions] = record["ActionCard"], record["ActionCard2"]
        a_num[0, :actions] = np.array(record["ActionNum"], dtype=np.float32).reshape(actions, S.WIDTH)
        a_valid[0, :actions] = 1
        action[0, :actions] = 1
    # 卡组画像 dump 里带着；万一缺了按全 0 补（C# 那一侧喂的也得是同一份，两边才吃的是同一个输入）。
    deck_num = np.array(record.get("DeckProfiles", np.zeros((9, S.PROFILE_LEN))), dtype=np.float32).reshape(1, 9, S.PROFILE_LEN)
    deck_valid = np.array(record.get("DeckValid", np.zeros(9)), dtype=np.float32).reshape(1, 9)
    return dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid, a_card=a_card, a_card2=a_card2,
                a_num=a_num, a_valid=a_valid, is_action=action, deck_num=deck_num, deck_valid=deck_valid)


def parity(args) -> int:
    """torch 对 onnxruntime：一批随机输入（批 4，种子 0）；给了 --samples 再加一批真实的决定（前 --limit 个能进网络的）；
    给了 --dump 再和模拟器里 ONNX Runtime 算出来的逐个决定、逐个输出比（dump 的值四舍五入到 6 位小数）。
    模型按 ONNX 元数据里的词表对齐装载，两边吃的是同一套卡牌序号；比的是 ONNX 实际导出的那些输出。
    过线是逐输出的最大偏差 < --tol（缺省 1e-4；ort_pack.py 的 fp16 旁挂对 fp32 用 2e-2）。"""
    import onnxruntime

    device = torch.device(args.device)
    torch.backends.cuda.matmul.allow_tf32 = False            # 对拍按严格的单精度比：TF32 只是 fit 的开关
    torch.set_float32_matmul_precision("highest")
    given = Path(args.model)
    model_path = given.with_suffix("") if given.suffix == ".pt" else given      # 给前缀或 <前缀>.pt 都行
    torch_path = model_path.with_suffix(".pt")
    if model_path.name.endswith(".fp16.onnx"):      # fp16 旁挂文件（ort_pack.py 造的）没有自己的 .pt：torch 参考是同前缀去掉 .fp16 的检查点
        torch_path = model_path.with_name(model_path.name.removesuffix(".fp16.onnx") + ".pt")
    session = onnxruntime.InferenceSession(str(model_path.with_suffix(".onnx")), providers=["CPUExecutionProvider"])
    meta = session.get_modelmeta().custom_metadata_map
    names = meta["outputs"].split("\n") if meta.get("outputs") else list(OUTPUTS)
    card_ids = meta["card_vocab"].split("\n") if meta.get("card_vocab") else None
    arch_names = meta["arch_vocab"].split("\n") if meta.get("arch_vocab") else None
    model = load_model(torch_path, device, card_ids=card_ids, arch_names=arch_names)
    if list(model.output_names) != names:
        raise ValueError(f"{model_path.with_suffix('.onnx')}: its metadata lists outputs {names}, the checkpoint's heads give {list(model.output_names)}")
    worst = defaultdict(float)

    def against_onnx(arrays: dict, what: str) -> None:
        with torch.no_grad():
            values = model(**{key: torch.from_numpy(value).to(device) for key, value in arrays.items()})
        for name, value in zip(names, values):
            mine, theirs = value.cpu().numpy(), session.run([name], arrays)[0]
            if name == "unseen":
                worst[f"{what}: unseen onnx against torch (decisions that differ)"] += int((mine != theirs).sum())
            else:
                worst[f"{what}: {name} onnx against torch"] = max(worst[f"{what}: {name} onnx against torch"],
                                                                  float(np.abs(mine.astype(np.float64) - theirs).max()))

    rng = np.random.default_rng(0)
    against_onnx(bench_feeds(rng, 4, len(card_ids) if card_ids else model.vocab, len(arch_names) if arch_names else model.deck.num_embeddings - 1),
                 "random batch")
    if args.samples:
        s = S.load(S.files_in(Path(args.samples)), seats=[int(x) for x in args.seats] if args.seats else None)
        if card_ids is not None and list(card_ids) != list(s.vocab):
            same = min(len(card_ids), len(s.vocab))
            first = next((k for k in range(same) if card_ids[k] != s.vocab[k]), same)
            theirs = s.vocab[first] if first < len(s.vocab) else "（样本词表到此为止）"
            mine = card_ids[first] if first < len(card_ids) else "（模型词表到此为止）"
            raise ValueError(
                f"{model_path.with_suffix('.onnx')}: its vocabulary ({len(card_ids)} cards) differs from the samples' "
                f"({len(s.vocab)}), first at index {first} ({theirs} against {mine}); the samples' batch numbers are "
                f"indices of the samples' own vocabulary, so this comparison is meaningless. An engine-aligned model "
                f"(tools/train_league.py export) takes parity --dump: the simulator feeds the engine's encoding.")
        idx = usable(s)[:args.limit]
        for part in iterate(s, s.row_kinds(), idx, 64, "cpu", trim=False):      # ONNX 是满形状：171 行、512 个动作
            against_onnx({key: value.numpy() for key, value in part.tensors.items()}, "real batch")
    records = 0
    if args.dump:
        for line in Path(args.dump).read_text(encoding="utf-8").splitlines():
            if not line.startswith("{"):
                continue
            record = json.loads(line)
            arrays = dump_batch(record)
            actions, held = len(record["ActionCard"]), min(record["Hand"], HAND_ROWS)
            with torch.no_grad():
                mine = {name: value.numpy() for name, value in zip(names, model(**{key: torch.from_numpy(value) for key, value in arrays.items()}))}
            for name in names:
                if name not in record or name == "unseen":
                    continue
                if name == "logits":
                    gap = float(np.abs(mine[name][0, :actions] - record[name]).max()) if actions else 0.0
                elif name == "keep":
                    gap = float(np.abs(mine[name][0, :held] - record[name][:held]).max()) if held else 0.0
                elif name in ("belief", "route"):
                    # 向量输出（信念 8 个、路线每类一个）：模拟器 dump 的是它那次推理拿到的整行，逐个比；宽度不一样就是错。
                    dumped = np.asarray(record[name], dtype=np.float64).reshape(-1)
                    gap = float(np.abs(mine[name][0].reshape(-1) - dumped).max()) if len(dumped) == len(mine[name][0]) else float("inf")
                else:
                    gap = abs(float(mine[name][0]) - record[name])
                worst[f"{name} torch against the simulator"] = max(worst[f"{name} torch against the simulator"], gap)
            records += 1
    differences = {key: value for key, value in worst.items() if "unseen" not in key}
    mismatches = sum(value for key, value in worst.items() if "unseen" in key)
    ok = max(differences.values(), default=0.0) < args.tol and mismatches == 0
    print("parity: " + "; ".join(f"{key} {value:.2e}" if "unseen" not in key else f"{key} {int(value)}" for key, value in worst.items())
          + f"; dump decisions {records}; {'ok' if ok else 'FAILED'}")
    print("RESULT " + json.dumps({"model": str(model_path), "outputs": names, "dump decisions": records, "worst differences": dict(worst), "ok": ok}))
    return 0 if ok else 1

# ---- bench ----------------------------------------------------------------------------------

def read_vocab(path: str) -> list[str]:
    """词表文件：一行一个 ID（fixture.py 的 --card-vocab / --arch-vocab 同一款：去空白，跳过空行）。"""
    return [line.strip() for line in Path(path).read_text(encoding="utf-8").splitlines() if line.strip()]


def sizes_arg(text: str) -> list[str]:
    """--sizes：逗号隔开的规模名，必须是 SIZES 的键。"""
    names = [x.strip().upper() for x in text.split(",") if x.strip()]
    unknown = [x for x in names if x not in M.SIZES]
    if unknown:
        raise argparse.ArgumentTypeError(f"unknown size {', '.join(unknown)}: SIZES holds {', '.join(sorted(M.SIZES))}")
    return names


def int_list(text: str) -> list[int]:
    """--batch：逗号隔开的整数。"""
    out = [int(x) for x in text.split(",") if x.strip()]
    if not out:
        raise argparse.ArgumentTypeError("no batch size given")
    return out


def weights(text: str) -> dict:
    """--weights：头名=权重，逗号隔开，例如 route=0,belief=0.5。没给的头用 DEFAULT_WEIGHTS。"""
    out = {}
    for item in text.split(","):
        if item.strip():
            head, weight = item.split("=")
            if head.strip() not in HEADS:
                raise argparse.ArgumentTypeError(f"unknown head {head.strip()!r}: the heads are {', '.join(HEADS)}")
            out[head.strip()] = float(weight)
    return out


def heads_arg(text: str) -> tuple:
    try:
        return M.head_set_arg(text)
    except ValueError as error:
        raise argparse.ArgumentTypeError(str(error)) from None


def bench_feeds(rng: np.random.Generator, batch: int, vocab: int, decks: int) -> dict:
    """满形状的随机输入（状态 171 行、动作 512 行全部有效）：量的是最坏形状的一次推理，不是真实局面的行数。"""
    card = rng.integers(-1, vocab, (batch, B.STATE_ROWS))
    card2 = rng.integers(-1, vocab, (batch, B.STATE_ROWS))
    deck = rng.integers(-1, max(1, decks), (batch, B.STATE_ROWS))
    num = rng.standard_normal((batch, B.STATE_ROWS, S.WIDTH)).astype(np.float32)
    kind = rng.integers(0, S.KINDS, (batch, B.STATE_ROWS))
    a_card = rng.integers(-1, vocab, (batch, B.ACTION_ROWS))
    a_card2 = rng.integers(-1, vocab, (batch, B.ACTION_ROWS))
    a_num = rng.standard_normal((batch, B.ACTION_ROWS, S.WIDTH)).astype(np.float32)
    deck_num = rng.standard_normal((batch, 9, S.PROFILE_LEN)).astype(np.float32)
    valid = np.ones((batch, B.STATE_ROWS), dtype=np.float32)
    a_valid = np.ones((batch, B.ACTION_ROWS), dtype=np.float32)
    is_action = np.ones((batch, B.ACTION_ROWS), dtype=np.float32)
    deck_valid = np.ones((batch, 9), dtype=np.float32)
    return dict(zip(INPUTS, (card.astype(np.int64), card2.astype(np.int64), deck.astype(np.int64), num,
                             kind.astype(np.int64), valid, a_card.astype(np.int64), a_card2.astype(np.int64),
                             a_num, a_valid, is_action, deck_num, deck_valid)))


def time_session(session, feeds: dict, runs: int) -> tuple[float, float]:
    """预热 10 次后量 runs 次 session.run（全部输出一次拿）：返回（中位、均值），秒。"""
    for _ in range(10):
        session.run(None, feeds)
    times = []
    for _ in range(runs):
        at = time.perf_counter()
        session.run(None, feeds)
        times.append(time.perf_counter() - at)
    return float(np.median(times)), float(np.mean(times))


def bench(args) -> int:
    """三个规模的时延基准（不读样本文件）：每档一个未训练的 v2 模型（torch.manual_seed(0)），export 出带词表元数据的
    ONNX，onnxruntime 单线程（IntraOpNumThreads=1，和调研口径一致）量一次推理：单条（批 1）和批 32 / 64 的平均
    每条，预热 10 次、量 --runs 次取中位和均值。每档一行，最后 RESULT 一行 JSON。"""
    import onnxruntime

    card_ids = read_vocab(args.card_vocab)
    arch_names = read_vocab(args.arch_vocab)
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    device = torch.device(args.device)
    rng = np.random.default_rng(0)
    results = {}
    for size in args.sizes:
        dim, layers, heads = M.SIZES[size]
        torch.manual_seed(0)
        model = Net(len(card_ids), dim=dim, heads=heads, layers=layers, decks=max(1, len(arch_names))).to(device)
        path = out / f"{size}.onnx"
        export(model, path, card_vocab=card_ids, arch_vocab=arch_names)
        options = onnxruntime.SessionOptions()
        options.intra_op_num_threads = 1
        session = onnxruntime.InferenceSession(str(path), sess_options=options, providers=["CPUExecutionProvider"])
        single = time_session(session, bench_feeds(rng, 1, len(card_ids), len(arch_names)), args.runs)
        leaves = {b: time_session(session, bench_feeds(rng, b, len(card_ids), len(arch_names)), args.runs) for b in args.batch}
        parameters = sum(p.numel() for p in model.parameters())
        results[size] = {"parameters": parameters,
                         "single ms": round(single[0] * 1e3, 3), "single mean ms": round(single[1] * 1e3, 3),
                         **{f"batch {b} ms/leaf": round(leaves[b][0] * 1e3 / b, 4) for b in args.batch},
                         **{f"batch {b} mean ms/leaf": round(leaves[b][1] * 1e3 / b, 4) for b in args.batch}}
        line = f"{size}: {parameters:,} parameters; single {single[0] * 1e3:.2f} ms (mean {single[1] * 1e3:.2f} ms)"
        for b in args.batch:
            line += f"; batch {b}: {leaves[b][0] * 1e3 / b:.3f} ms/leaf (mean {leaves[b][1] * 1e3 / b:.3f} ms)"
        print(line, flush=True)
    print("RESULT " + json.dumps({"sizes": results, "batches": args.batch, "runs": args.runs}))
    return 0

# ---- 命令行 ---------------------------------------------------------------------------------

def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="train the league's value network (seven heads) from simulator samples")
    commands = parser.add_subparsers(dest="command", required=True)
    device = "cuda" if torch.cuda.is_available() else "cpu"
    if device == "cpu":
        print("warning: cuda is not available, fit falls back to cpu (an order of magnitude slower);"
              " set it up or pass --device explicitly", file=sys.stderr)
    run = commands.add_parser("fit", help="fit the heads on sample files; holdout split by seed; writes .pt, .onnx and .json")
    run.add_argument("--samples", required=True)
    run.add_argument("--extra", nargs="*", default=None,
                     help="more sample directories; every game in them takes the same seed rule and mostly trains")
    run.add_argument("--out", required=True, help="path prefix: <out>.pt, <out>.onnx and <out>.json are written")
    run.add_argument("--seats", nargs="*", help="only these seats' decisions (1, 2); default both")
    run.add_argument("--strict-admission", action=argparse.BooleanOptionalAction, default=True,
                     help="exclude games with a crash, no result, an actual blank play, a replay mismatch or unknown quality")
    run.add_argument("--heads", type=heads_arg, default=HEAD_SETS["v2"], help="value (V), v1 (value, policy, keep), v2 (all seven), or head names joined by '+'")
    run.add_argument("--weights", type=weights, default={}, help="head weights, e.g. route=0,belief=0.5; a head with weight 0 is not trained or exported")
    run.add_argument("--unimplemented-weight", type=float, default=1.0,
                     help="weight for decisions whose action rows carry an unimplemented card (implemented-dump.tsv);"
                          " 1 keeps every decision, which is the default")
    run.add_argument("--unfinished-weight", type=float, default=1.0,
                     help="weight for decisions in records that never finished (stalled or crashed);"
                          " 1 keeps every decision, which is the default")
    run.add_argument("--implemented-dump", default=None, help="the implemented-census TSV; default the one defshape.py names")
    run.add_argument("--criticality-weight", type=float, default=0.0,
                     help="weight decisions by how decided their root visits are: w = 1 + alpha*(1 - normalised entropy"
                          " of the visits), renormalised to mean 1 over all decisions; 0 (default) leaves every weight"
                          " alone; multiplies --unimplemented-weight when both are on")
    run.add_argument("--waste-manifest", default=None,
                     help="mana_waste.py's manifest (solostone-mana-waste/1): every game whose wasted mana exceeds"
                          " the manifest's threshold gets each of its decisions' weight multiplied by --waste-factor;"
                          " files the manifest does not name are untouched, which is also the default")
    run.add_argument("--waste-factor", type=float, default=0.25,
                     help="weight for the waste manifest's flagged games (default 0.25); multiplies"
                          " --unimplemented-weight and --criticality-weight when they are on")
    run.add_argument("--epochs", type=int, default=40, help="epoch cap (default 40)")
    run.add_argument("--batch", type=int, default=512)
    run.add_argument("--lr", type=float, default=3e-4)
    run.add_argument("--decay", type=float, default=0.01, help="AdamW weight decay; the two embedding tables always get 0")
    run.add_argument("--clip", type=float, default=1.0)
    run.add_argument("--patience", type=int, default=5, help="stop when the held-out selection reading (--select) has not improved for this many epochs")
    run.add_argument("--holdout-frac", type=float, default=HOLDOUT_FRACTION, help="share of seeds held out (the rule is written into the checkpoint)")
    run.add_argument("--size", choices=sorted(M.SIZES), default="M")
    run.add_argument("--init", help="continue from this checkpoint (.pt): weights aligned by card ID and archetype name, route centres carried")
    run.add_argument("--seed", type=int, default=1)
    run.add_argument("--device", default=device)
    run.add_argument("--buckets", action=argparse.BooleanOptionalAction, default=False,
                     help="length-bucketed batches (default off: measured worse at two epochs on the shard, held-out Brier 0.209 against 0.2045,"
                          " for 35 s against 50 s an epoch): every 64 batches' decisions are sorted into bands of 8 state rows and of action"
                          " rows by powers of two, mulligan decisions are spread over every batch, the batch order is shuffled")
    run.add_argument("--tf32", action=argparse.BooleanOptionalAction, default=True,
                     help="TF32 for matmuls on CUDA; losses stay fp32; recorded in the checkpoint")
    run.add_argument("--prefetch", action=argparse.BooleanOptionalAction, default=True,
                     help="build the next batches in a background thread while the GPU works")
    run.add_argument("--identity-dropout", type=float, default=0.0,
                     help="training-time identity dropout: each decision loses its opponent-candidate identity, and separately its own"
                          " archetype identity, with this probability, so the value head must also read the board (default 0, off);"
                          " inference, scoring and export are unchanged")
    run.add_argument("--value-gamma", type=float, default=4.0, help="旧标量检查点迁移成分布头的 γ；γ 越小迁移探针越容易过线（真实数据上 4.0 探到 0.0395，3.0 理论上限 0.016）")
    run.add_argument("--value-lambda", type=float, default=1.0,
                     help="价值目标的 λ 混合：target = λ·终局两热 + (1−λ)·搜索根值单点（search_value 非 NaN 的决定，"
                          "质量放到根值四舍五入到的支持点上；NaN 的决定照旧纯终局）。1.0（缺省）逐位现状；"
                          "只作用于分布头的交叉熵路")
    run.add_argument("--select", choices=tuple(SELECT), default="pooled",
                     help="早停与 best 选模看的留出读数：pooled = 总体 Brier（缺省，逐位现状）；within = 层内 Brier"
                          "（brier_within：按我方×对方原型分组、组内均值等权平均——认对阵表的大阵收益不再主导口径）；"
                          "agreement = 行为头总一致率（越高越好——Brier 口径留 e1 时 value 头早熟退化会把 behavior"
                          " 头仍在爬的权重一起丢掉，base-v1 首测的教训）")
    run.set_defaults(work=fit)
    look = commands.add_parser("evaluate", help="the evaluation table on the held-out seeds, several models side by side")
    look.add_argument("--models", nargs="+", required=True, help="checkpoints (.pt), e.g. V.pt v1.pt v2.pt")
    look.add_argument("--samples", required=True)
    look.add_argument("--seats", nargs="*")
    look.add_argument("--strict-admission", action="store_true",
                      help="apply strict admission to the table (also enabled by any strict checkpoint)")
    look.add_argument("--out", help="where to write the table (JSON); default <first model>.table.json")
    look.add_argument("--names", help="cards.zh.json for official card names in the route table (default facts/league/source/cards.zh.json)")
    look.add_argument("--device", default=device)
    look.set_defaults(work=evaluate)
    check = commands.add_parser("parity", help="torch against onnxruntime on a random batch, a real batch and a simulator dump")
    check.add_argument("--model", required=True, help="a fitted prefix: reads <model>.pt and <model>.onnx (an exported prefix works too)")
    check.add_argument("--dump", help="what the simulator's --dump-model wrote")
    check.add_argument("--samples", help="a directory of sample files: the first --limit usable decisions are checked too")
    check.add_argument("--seats", nargs="*")
    check.add_argument("--limit", type=int, default=2048)
    check.add_argument("--tol", type=float, default=1e-4,
                       help="per-output max deviation that counts as a pass (default keeps the old 1e-4; the fp16 sidecar gate passes 2e-2)")
    check.add_argument("--device", default="cpu")
    check.set_defaults(work=parity)
    hand = commands.add_parser("export", help="align a checkpoint to the engine's current vocabularies by card ID and archetype name;"
                                             " writes .onnx, .pt and .json")
    hand.add_argument("--model", required=True, help="a fitted checkpoint (.pt)")
    hand.add_argument("--card-vocab", required=True, help="the engine's card vocabulary: one card ID a line, in the engine's order")
    hand.add_argument("--arch-vocab", required=True, help="the engine's archetype names: one a line, in its order")
    hand.add_argument("--out", required=True, help="path prefix: <out>.onnx, <out>.pt and <out>.json are written")
    hand.add_argument("--seed", type=int, default=0, help="seed of the fresh rows for ids the checkpoint lacks")
    hand.add_argument("--device", default="cpu")
    hand.set_defaults(work=export_aligned)
    how = commands.add_parser("winloss", help="how the Boarlock games of a simulator run were won and lost, by archetype")
    how.add_argument("--run", required=True, help="the run's directory: t-<i>.tsv and shard<i>of6-<seed>-seat<n>.ls4")
    how.add_argument("--seed", type=int, required=True)
    how.set_defaults(work=lambda args: winloss.show(args.run, args.seed))
    mark = commands.add_parser("bench", help="ONNX latency per size on untrained nets (seed 0), onnxruntime single-thread")
    mark.add_argument("--sizes", type=sizes_arg, default="S,M,L", help="comma-separated SIZES keys (default S,M,L)")
    mark.add_argument("--card-vocab", required=True, help="one card id per line (fixture.py's --card-vocab format)")
    mark.add_argument("--arch-vocab", required=True, help="one archetype name per line (fixture.py's --arch-vocab format)")
    mark.add_argument("--out", required=True, help="directory the per-size .onnx files are written to")
    mark.add_argument("--device", default="cpu")
    mark.add_argument("--batch", type=int_list, default=[32, 64], help="comma-separated batch sizes (default 32,64)")
    mark.add_argument("--runs", type=int, default=200, help="timed runs per measurement, after 10 warmups")
    mark.set_defaults(work=bench)
    args = parser.parse_args(argv)
    if getattr(args, "work", None) is fit:
        # 统一日志（tools/league/logsetup.py 是唯一定义处）：fit 这类长跑自己落一份 train 域的任务日志，
        # stdout/stderr（tqdm 的进度条在内）同时镜像进去；stdout 照旧流向调用方，重定向不重定向都有一份。
        from .. import logsetup
        path = logsetup.attach("train", "fit", "train_league.py fit")
        print(f"job log: {path}", flush=True)
    return args.work(args)
