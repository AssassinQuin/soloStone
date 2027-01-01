"""根据已核验语料训练候选模型，输出检查点和评估记录。"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import importlib.util
import json
import math
import os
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
from . import corpus as datasets
from . import reporting, selection
from . import model as M
from . import samples as S
from .batches import brief, iterate, loss_of, prefetch, score, targets, training_cards
from .checkpoints import load_model, read_checkpoint, save_model
from .heads import ALL_WEIGHTS, ALL_HEADS
from .model import Net, drop_identity, export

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
    # 纯参数的范围校验放在数据检查之前：空留出这类数据问题不该抢在参数错前面报错。
    if not 0.0 <= args.identity_dropout <= 1.0:
        raise ValueError(f"--identity-dropout {args.identity_dropout:g} is outside [0, 1]")
    if not 0.0 <= args.value_lambda <= 1.0:
        raise ValueError(f"--value-lambda {args.value_lambda:g} is outside [0, 1]")
    corpus = datasets.verify(args.corpus)
    paths, mod, below = corpus.paths, corpus.mod, corpus.below
    s = corpus.load()
    train_idx, hold_idx, hold_game, admitted, admission, split_codes = corpus.divide(s)
    if admission is not None:
        print(f"admission: {json.dumps(admission)}", flush=True)
    heads = tuple(args.heads)
    weights = {**ALL_WEIGHTS, **args.weights}
    trained = tuple(head for head in ALL_HEADS if head in heads and weights.get(head, 0) > 0)
    if "keep" in trained and not B.keep_rows(s, train_idx).any():
        print("no supervised mulligans in training, omitting keep", flush=True)
        trained = tuple(head for head in trained if head != "keep")
    # 验证集只能给选定的指标打分，不能反过来决定训练任务。
    has_search = np.any(s.label[train_idx] == -2)
    selector, metric = selection.choose(args.select, trained, has_search)
    # 第二检查点（--also）：搜索训练按访问分布选模会让值头过拟合轮次漂走（round-1 实测 brier 0.169@1 → 0.231@9），
    # 两个指标各留一份落盘，读到哪份由下游挑。同一个指标就不重复落。
    alt_selector, alt_metric = "", None
    if getattr(args, "also", ""):
        alt_selector, alt_metric = selection.choose(args.also, trained, has_search)
        if alt_selector == selector:
            alt_selector, alt_metric = "", None
    if "visits" in (selector, alt_selector):
        option = "--select" if selector == "visits" else "--also"
        for name, indices in (("training", train_idx), ("holdout", hold_idx)):
            if next(B.visit_rows(s, indices), None) is None:
                raise ValueError(f"{option} visits requires nonzero multi-action visits in {name}")
    dim, layers, attention = M.SIZES[args.size]
    init = read_checkpoint(Path(args.init)) if args.init else None
    if init is not None:
        corpus.check_parent(init)
    kinds = s.row_kinds()
    if init is not None and (init["dim"], init["layers"], init["heads"]) != (dim, layers, attention):
        raise ValueError(f"--size {args.size} is {(dim, layers, attention)} but --init {args.init} was fitted at "
                         f"{(init['dim'], init['layers'], init['heads'])}; pass the matching --size")
    routes = None
    if "route" in trained:
        train_won = np.flatnonzero(s.won() & ~hold_game & admitted)
        if init is not None and init.get("route"):
            routes = S.Routes.from_json(init["route"], s.vocab).extended(s, train_won, args.seed)
        else:
            routes = S.Routes.fit(s, train_won, M.ROUTE_CLASSES, seed=args.seed)
    # 价值目标的 λ 混合（--value-lambda，缺省 1.0）：1.0 时 targets 不建混合目标，训练一个数字不变。
    t = targets(s, routes, value_lambda=args.value_lambda, horizon="horizon" in trained)
    sample_w, weights_note = None, None
    coverage = {"train": reporting.coverage(s, t, train_idx), "holdout": reporting.coverage(s, t, hold_idx)}
    print("coverage: " + json.dumps(coverage), flush=True)
    # 搜索出口的分账（格式 5 的质量块）：拒答/填充/退回碰过多少搜索决定，一眼看出这批样本的搜索有没有在正常出票。
    refusal = {"train": reporting.refusal_report(s, train_idx), "holdout": reporting.refusal_report(s, hold_idx)}
    print("search quality: " + json.dumps(reporting.json_metrics(refusal)), flush=True)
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
          f" {len(hold_idx)} held out of {int(((split_codes == datasets.VALIDATION) & admitted).sum())} records;"
          f" {len(train_idx) + len(hold_idx)} of {s.decisions} fit the network);"
          f" vocabulary {len(s.vocab)} cards, {len(s.arch_names)} archetypes; holdout rule: splitmix64(seed) mod {mod} < {below};"
          f" loaded and labelled in {time.time() - started:.1f} s", flush=True)
    if routes is not None:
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
    if getattr(args, "card_features", False) and not model.mechanics:
        model.enable_mechanics(s.vocab)
    mask_rate = getattr(args, "card_mask", 0.)
    if not 0 <= mask_rate <= 1 or (mask_rate and not model.mechanics):
        raise ValueError("--card-mask requires card features and a rate in [0, 1]")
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
          f" stops when the held-out {metric.title} has not improved"
          f" for {args.patience} epochs (selection {selector}); identity dropout {args.identity_dropout:g}"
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
    best, best_state, best_epoch, stale, history = None, None, 0, 0, []
    alt_best, alt_state, alt_epoch = None, None, 0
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
                if mask_rate:
                    seeds = np.asarray(s.seed[s.game[batch.idx]], dtype=np.int64)
                    salt = (int(args.seed) + int(epoch) * 104729) % 2147483647
                    keys = ((seeds % 2147483647) * 1000033 + salt) % 2147483647
                    batch.tensors["card_mask_seed"] = torch.as_tensor(keys, device=device)
                    batch.tensors["card_mask_rate"] = mask_rate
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
        # 第二指标在早停判定之前跟踪：早停 break 不能跳过它的改进轮（两个指标的最佳轮不重合是常态）。
        # 非有限值（留出里没有访问行时 visit_ce 是 None）不立基准——全程无值就不落第二份。
        alt_value = result.get(alt_metric.key) if alt_metric is not None else None
        if alt_value is not None and math.isfinite(alt_value) and alt_metric.improved(result, alt_best):
            alt_best, alt_epoch = result, epoch
            alt_state = {key: value.detach().cpu().clone() for key, value in model.state_dict().items()}
        print(f"epoch {epoch}/{args.epochs}: loss {result['train loss']:.4f}"
              f" ({', '.join(f'{key} {value:.4f}' for key, value in result['train losses'].items())}); held out: {brief(result)};"
              f" {result['train seconds']} s train, {result['evaluate seconds']} s evaluate", flush=True)
        epochs_bar.set_postfix_str(f"loss {result['train loss']:.4f}, held out {brief(result)}")
        if metric.improved(result, best):
            best, best_epoch, stale = result, epoch, 0
            best_state = {key: value.detach().cpu().clone() for key, value in model.state_dict().items()}
        else:
            stale += 1
            if stale >= args.patience:
                print(f"stopped early: the held-out {metric.title} has not improved for {stale} epochs"
                      f" (best {best[metric.key]:.4f} at epoch {best_epoch})", flush=True)
                break
    model.load_state_dict(best_state)
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    routes_json = routes.to_json(s.vocab) if routes is not None else None
    cache = s.cache
    if cache is not None:                         # 缓存目录记相对当前目录的（和 --samples 的记法一样）；跨盘符的没有相对路径，照实
        try:
            cache = os.path.relpath(cache)
        except ValueError:
            pass
    fit_record = {"epochs run": len(history), "best epoch": best_epoch, **reporting.brier_history(history, best), "stopped early": stale >= args.patience,
                  "held-out result": best, "history": history, "seconds": round(time.time() - started, 1),
                  "size": args.size, "lr": args.lr, "batch": args.batch, "weight decay": args.decay, "clip": args.clip,
                  "patience": args.patience, "epoch cap": args.epochs, "seed": args.seed, "init": args.init,
                  "buckets": bool(args.buckets), "tf32": tf32, "prefetch": bool(args.prefetch), "cache": cache,
                  "card_mask": mask_rate, "card_features": model.mechanics,
                  "identity dropout": float(args.identity_dropout), "sample weights": weights_note,
                  "criticality alpha": float(args.criticality_weight), "waste weights": waste_note,
                  "value_lambda": float(args.value_lambda), "select": selector,
                  "value_bins": int(model.value_bins), "value_gamma": (value_init or {}).get("gamma"),
                  "value init": value_init}
    fit_record["coverage"] = coverage
    fit_record["search quality"] = refusal
    fit_record["admission"] = admission
    fit_record["corpus_sha256"] = corpus.digest
    if alt_metric is not None and alt_best is not None:
        fit_record["also"] = {"select": alt_selector, "best epoch": alt_epoch}
    data = {"files": len(paths), "corpus": str(args.corpus), "records": s.games, "decisions": s.decisions,
            "trained decisions": len(train_idx), "held-out decisions": len(hold_idx)}
    split = {"mod": mod, "below": below, "rule": "hash"}
    if corpus.partition_file is not None:
        split.update(corpus.split_identity())
    save_model(model, out.with_suffix(".pt"), s.vocab, s.arch_names, split={**split, "fraction": below / mod},
               route=routes_json, weights={head: weights[head] for head in trained}, fit=fit_record, data=data)
    if importlib.util.find_spec("onnx") is None:      # 系统的 Python 没有 onnx：检查点照常存，导出要在训练用的虚拟环境里做
        exported = None
        print(f"onnx is not installed in this Python: {out.with_suffix('.onnx')} was not written (the checkpoint was);"
              " export it with the training venv", flush=True)
    else:
        export(model, out.with_suffix(".onnx"), card_vocab=s.vocab, arch_vocab=s.arch_names,
               metadata={"route_centres": json.dumps(routes_json, ensure_ascii=False)} if routes_json else {})
        exported = str(out.with_suffix(".onnx"))
    summary = {"model": str(out), "onnx": exported, "checkpoint": str(out.with_suffix(".pt")), "size": args.size,
               "heads": list(trained), "outputs": list(model.output_names), "split": split, "data": data,
               "routes": routes.representatives(s.vocab) if routes is not None else {}, "fit": fit_record}
    summary = reporting.json_metrics(summary)
    out.with_suffix(".json").write_text(json.dumps(summary, ensure_ascii=False, allow_nan=False, indent=1), encoding="utf-8")
    if alt_metric is not None:
        if alt_best is None:
            print(f"--also {alt_selector}: the {alt_metric.title} never produced a finite value on this holdout; no second checkpoint", flush=True)
        elif alt_epoch == best_epoch:
            print(f"--also {alt_selector}: the {alt_metric.title} picks the same epoch {best_epoch}; the primary artifacts already hold it", flush=True)
        else:
            alt_out = out.with_name(f"{out.name}-{alt_selector}")
            model.load_state_dict(alt_state)
            alt_record = dict(fit_record)
            alt_record["best epoch"] = alt_epoch
            alt_record["select"] = f"{selector}+{alt_selector}"
            alt_record.update(reporting.brier_history(history, alt_best))
            alt_record["held-out result"] = alt_best
            save_model(model, alt_out.with_suffix(".pt"), s.vocab, s.arch_names,
                       split={**split, "fraction": below / mod},
                       route=routes_json, weights={head: weights[head] for head in trained}, fit=alt_record, data=data)
            alt_exported = None
            if importlib.util.find_spec("onnx") is not None:
                export(model, alt_out.with_suffix(".onnx"), card_vocab=s.vocab, arch_vocab=s.arch_names,
                       metadata={"route_centres": json.dumps(routes_json, ensure_ascii=False)} if routes_json else {})
                alt_exported = str(alt_out.with_suffix(".onnx"))
            alt_summary = {"model": str(alt_out), "onnx": alt_exported, "checkpoint": str(alt_out.with_suffix(".pt")), "size": args.size,
                           "heads": list(trained), "outputs": list(model.output_names), "split": split,
                           "data": data, "routes": routes.representatives(s.vocab) if routes is not None else {}, "fit": alt_record}
            alt_summary = reporting.json_metrics(alt_summary)
            alt_out.with_suffix(".json").write_text(json.dumps(alt_summary, ensure_ascii=False, allow_nan=False, indent=1), encoding="utf-8")
            print(f"wrote {alt_out.with_suffix('.pt')} and {alt_exported or 'no .onnx (onnx missing)'}; best held-out {alt_metric.key} {alt_best[alt_metric.key]:.4f}"
                  f" (select {alt_selector}) at epoch {alt_epoch} of {len(history)}", flush=True)
            model.load_state_dict(best_state)
    print(f"wrote {out.with_suffix('.pt')}, {exported or 'no .onnx (onnx missing)'} and {out.with_suffix('.json')}; best held-out {metric.key} {best[metric.key]:.4f}"
          f" (select {selector}) at epoch {best_epoch} of {len(history)}; {time.time() - started:.1f} s", flush=True)
    print(f"fit exports in the samples' vocabulary ({len(s.vocab):,} cards); for the engine's current one align it by card ID:"
          f" python -I -B tools/train_league.py export --model {out.with_suffix('.pt')} --card-vocab <the engine's card ids, one a line>"
          f" --arch-vocab <its archetype names, one a line> --out <prefix>", flush=True)
    print("RESULT " + json.dumps(summary, ensure_ascii=False))
    return 0
