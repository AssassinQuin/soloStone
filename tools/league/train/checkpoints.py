"""检查点：按卡牌 ID 和原型名对齐存盘、读盘、装载。"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import torch

from . import samples as S
from . import corpus as datasets
from .heads import HEAD_SETS, head_set_name
from .model import VALUE_BINS, VALUE_GAMMA, VALUE_PROBE_TOL, Net

# ---- 检查点 ---------------------------------------------------------------------------------

def save_model(model: Net, path, card_ids, arch_names, **extra) -> None:
    """检查点按 ID 存：card_ids 是卡牌身份嵌入和 seen 的行次序，arch_names 是原型嵌入的行次序。
    结构常数（宽、层数、注意力头数、画像长度、路线类数、value 头的格数）、头集和训练过的头名也存；extra 是训练器添的
    （路线聚类、切分规则、权重、训练记录）。value_bins 是 round-6 起才有的键：旧检查点没有它，读的时候按标量头（1）算。
    切分规则 split 里在有牌表分区时还补上切分身份（规则版本、分区文件摘要，corpus.split_identity）：fit 自己组装 split 时不带
    这两个键，续训的 check_parent 要靠它们核对，所以这里按正在训的那份清单（corpus.active）补——fit 记录里的语料摘要和它对得上、
    且清单带分区文件才补；不带分区的语料 split 逐键照旧（缺这两个键就读作只按种子切），对齐导出和测试里存的检查点不受影响。"""
    split, record = extra.get("split"), extra.get("fit")
    current = datasets.active()
    if (isinstance(split, dict) and current is not None and current.partition_file is not None and isinstance(record, dict)
            and record.get("corpus_sha256") == current.digest):
        extra["split"] = {**split, **current.split_identity()}
    torch.save({"state": model.state_dict(), "card_ids": list(card_ids), "arch_names": list(arch_names),
                "vocab": len(card_ids), "decks": model.deck.num_embeddings - 1, "profiles": model.profiles,
                "route_classes": model.route.out_features, "dim": model.dim, "heads": model.blocks[0].heads,
                "layers": len(model.blocks), "head_set": head_set_name(model.heads), "trained": sorted(model.heads),
                "value_bins": int(model.value_bins),
                **extra}, path)


def read_checkpoint(path) -> dict:
    return torch.load(path, map_location="cpu", weights_only=False)


def load_model(path, device, card_ids=None, arch_names=None, heads=None, probe=None, value_bins=None,
               gamma: float = VALUE_GAMMA, calibrate=None) -> Net:
    """读检查点。card_ids / arch_names 给了就按卡牌 ID、按原型名对齐：两边都有的行照搬，新卡和原型是网络自己的
    小初值行（seen 是 0），检查点有而新词表没有的卡行留在 model.carried、原型行留在 model.carried_arch 里。
    不给就按存盘时的词表原样读。heads 给了就只算这些头，不给用检查点里训练过的头（trained）。
    指针网络之前的检查点（没有 route_classes）和没有卡牌 ID 的在这里就报错，不会错着读。
    value 头的形状迁移（round-6 的 two-hot，只发生在按 ID 对齐这一条路上）：旧检查点没有 value_bins（标量头、
    末层 [1,dim]），调用方给了 value_bins（fit 传现在的 VALUE_BINS）就升到那个格数建新网络——先在 state dict
    里改尾层形状再 strict 装载：weight 每行 = γ·s_b 乘旧的 [1,dim] 行（logits_b = γ·s_b·z，z=0 时期望 0.5，单调性靠 γ）、
    bias_b = γ·(s_b−0.5)·b_old（softmax 里常数项不变，等价于 γ·s_b·z_old）。不给 value_bins 就按存盘形状建，evaluate、
    parity、export 的缺省路径和过去逐位一致。probe 是一小批决定的原样输入（13 个张量，新词表索引空间；
    喂旧模型前自动映射回旧词表空间）：
    给了就在它上面对比新旧 value，平均 |Δ| < VALUE_PROBE_TOL 才收；超线降级「只带主干」，value 尾层零初始化（E≡0.5）。
    走了哪条路记在 model.value_init（fit 抄进 fit_record）：path 是 native（形状相同原样装载）/ migrated / downgraded，
    带格数、γ 和探针的平均 |Δ|。"""
    saved = read_checkpoint(path)
    saved_ids = saved.get("card_ids")
    if saved_ids is None:
        raise ValueError(f"{path}: the checkpoint carries no card IDs (it was saved before format 3); it cannot be loaded by ID")
    if "route_classes" not in saved:
        raise ValueError(f"{path}: the checkpoint has no route_classes (it predates the pointer network and cannot be loaded)")
    saved_arch = saved.get("arch_names")
    # 旧检查点没有 value_bins：按标量头（1）建旧网络；要不要把新网络升到分布头的格数由调用方定（fit 给 value_bins）。
    saved_bins = int(saved.get("value_bins", 1))
    sizes = dict(dim=saved["dim"], heads=saved["heads"], layers=saved["layers"],
                 profiles=saved.get("profiles", S.PROFILE_LEN), route_classes=saved["route_classes"],
                 value_bins=saved_bins)
    trained = tuple(saved.get("trained") or HEAD_SETS["v2"])
    if card_ids is None:
        if arch_names is not None and saved_arch is not None and list(arch_names) != list(saved_arch):
            raise ValueError(f"{path}: the archetype names differ from the checkpoint's and no card vocabulary was given to align by")
        model = Net(saved["vocab"], decks=saved["decks"], **sizes).to(device)
        model.load_state_dict(saved["state"])
        model.carried, model.carried_arch = {}, {}
        model.set_heads(heads or trained)
        return model.eval()
    ids = list(card_ids)
    align_arch = arch_names is not None
    decks = max(1, len(arch_names)) if align_arch else saved["decks"]
    if align_arch and saved_arch is None and decks != saved["decks"]:
        raise ValueError(f"{path}: the checkpoint carries no archetype names; its deck table cannot be rebuilt for {decks} archetypes")
    # 新网络的 value 头格数：给了用给定的（fit 传现在的格数，把旧标量检查点升上来）；不给就按存盘形状原样建——
    # evaluate / parity / export 走缺省，旧检查点装出来和过去逐位一致，迁移只发生在 fit 的 --init 这条路上。
    new_bins = int(value_bins) if value_bins is not None else saved_bins
    model = Net(len(ids), decks=decks, **{**sizes, "value_bins": new_bins}).to(device)
    model.carried, model.carried_arch = {}, {}
    old = Net(saved["vocab"], decks=saved["decks"], **sizes).to(device)
    old.load_state_dict(saved["state"])
    rows = {cid: i for i, cid in enumerate(saved_ids)}
    have = set(ids)
    with torch.no_grad():
        for j, cid in enumerate(ids):
            i = rows.get(cid)
            if i is not None:
                model.card.weight[j].copy_(old.card.weight[i])
                model.seen[j] = old.seen[i]
        model.carried = {cid: old.card.weight[i].detach().cpu().clone() for cid, i in sorted(rows.items()) if cid not in have}
        if align_arch and saved_arch is not None:
            seats = {name: k for k, name in enumerate(saved_arch)}
            held = set(arch_names)
            for j, name in enumerate(arch_names):
                k = seats.get(name)
                if k is not None:
                    model.deck.weight[j].copy_(old.deck.weight[k])
            model.carried_arch = {name: old.deck.weight[k].detach().cpu().clone() for name, k in sorted(seats.items()) if name not in held}
    state = dict(saved["state"])
    state["card.weight"] = model.card.weight.detach().clone()
    state["deck.weight"] = model.deck.weight.detach().clone() if align_arch and saved_arch is not None else saved["state"]["deck.weight"]
    state["seen"] = model.seen.detach().clone()
    tail = len(model.value) - 1                     # value 头 Sequential 的末层（Linear(dim, bins)）在 state dict 里的下标
    migrated = new_bins != saved_bins
    if migrated:
        # 迁移手术必须先改形状再装载：state dict 是 strict 的。support 在 CPU 上算（state 还没进设备，load_state_dict 自己拷）。
        support = model.support.detach().to("cpu")
        weight, bias = state[f"value.{tail}.weight"].float(), state[f"value.{tail}.bias"].float().reshape(1)
        with torch.no_grad():
            state[f"value.{tail}.weight"] = (gamma * support)[:, None] * weight   # [1,dim] 逐行广播后再按支持点缩放
            state[f"value.{tail}.bias"] = gamma * (support - 0.5) * bias
    model.value_init = {"path": "migrated" if migrated else "native", "bins": [saved_bins, new_bins],
                        "gamma": float(gamma) if migrated else None}
    model.load_state_dict(state)
    if migrated and probe is not None and "value" in model.heads and "value" in old.heads:
        # 探针/校准批是新词表索引空间的张量，旧模型的嵌入与 seen 表按存盘词表建——喂 old 前先把卡牌与原型
        # 索引映射回旧空间（照 ID/名字对齐的换位，新卡与新原型置 -1 走「无」哨兵）；不映射则词表一扩就索引越界，
        # 没扩时索引平移也让新旧 value 的对比读错行，闸就失效了。
        card_map = torch.full((len(ids),), -1, dtype=torch.long)
        for j, cid in enumerate(ids):
            i = rows.get(cid)
            if i is not None:
                card_map[j] = i
        seat_map = None
        if align_arch and saved_arch is not None:
            seat_rows = {name: k for k, name in enumerate(saved_arch)}
            seat_map = torch.full((len(arch_names),), -1, dtype=torch.long)
            for j, name in enumerate(arch_names):
                k = seat_rows.get(name)
                if k is not None:
                    seat_map[j] = k

        def to_old_space(feeds):
            out = dict(feeds)
            cmap = card_map.to(out["card"].device)
            for key in ("card", "card2", "a_card", "a_card2"):
                t = out[key]
                out[key] = torch.where(t < 0, t, cmap[t.clamp_min(0)])
            if seat_map is not None and "deck" in out:
                smap = seat_map.to(out["deck"].device)
                t = out["deck"]
                out["deck"] = torch.where(t < 0, t, smap[t.clamp_min(0)])
            return out

        with torch.no_grad():
            old_value = dict(zip(old.output_names, old(**to_old_space(probe))))["value"]
            new_value = dict(zip(model.output_names, model(**probe)))["value"]
            delta = float((new_value - old_value).abs().mean())
        model.value_init["mean_abs_delta"] = delta
        if delta >= VALUE_PROBE_TOL:
            # γ 缩放映射到不了收留线（真实数据全族扫描 3–12 最优 0.0395+）：先试尾层校准——以旧头输出为目标的
            # 小规模尾层解（特征一次前向预计算，只动 17×dim 尾层，几百步内敛；calibrate 批是训练侧决定，不碰
            # 探针的留出批，检查仍是独立复核）。校准也到不了线才降级。
            calibrated = False
            if calibrate is not None and saved_bins == 1:
                calibrated = _calibrate_value_tail(model, old, tail, calibrate, to_old_space(calibrate), probe,
                                                   to_old_space(probe), device)
                if calibrated:
                    delta = model.value_init["mean_abs_delta"]
            if not calibrated:
                # 降级：只带主干，value 尾层零初始化——softmax(0) 在支持点上均匀，期望 E≡0.5。
                with torch.no_grad():
                    model.value[tail].weight.zero_()
                    model.value[tail].bias.zero_()
                model.value_init["path"] = "downgraded"
    model.set_heads(heads or trained)
    return model.eval()


def _calibrate_value_tail(model: Net, old: Net, tail: int, calibrate, old_calibrate, probe, old_probe, device) -> bool:
    """迁移尾层的净化式校准：把主干特征 f 一次前向预计算（value 头前两层不动，迁移只换了末层，f 对新旧头一致），
    目标 = 旧标量头输出的 two-hot 分箱，只优化 17×dim 尾层到收敛；再在探针批上独立复核。过线返回 True 并把
    mean_abs_delta / path 写进 model.value_init。calibrate/probe 是新词表空间的批（喂 model），
    old_calibrate/old_probe 是 load_model 映射回旧词表空间的同内容批（喂 old）。"""
    import torch
    from .batches import _two_hot

    captured = {}
    hook = model.value[1].register_forward_hook(lambda _m, _i, out: captured.update(f=out.detach()))
    try:
        with torch.no_grad():
            model(**calibrate)
            old_v = dict(zip(old.output_names, old(**old_calibrate)))["value"].float()
    finally:
        hook.remove()
    f = captured["f"]                                   # [N, dim]，主干特征（两代头共享）
    q = _two_hot(old_v, model.value_bins).to(device)
    weight = model.value[tail].weight.detach().clone().requires_grad_(True)
    bias = model.value[tail].bias.detach().clone().requires_grad_(True)
    opt = torch.optim.Adam([weight, bias], lr=0.02)
    for _ in range(400):
        opt.zero_grad()
        loss = torch.nn.functional.cross_entropy(f @ weight.T + bias, q)
        loss.backward()
        opt.step()
    with torch.no_grad():
        model.value[tail].weight.copy_(weight)
        model.value[tail].bias.copy_(bias)
        new_value = dict(zip(model.output_names, model(**probe)))["value"]
        old_value = dict(zip(old.output_names, old(**old_probe)))["value"]
        delta = float((new_value - old_value).abs().mean())
    model.value_init["mean_abs_delta"] = delta
    model.value_init["path"] = "calibrated"
    return delta < VALUE_PROBE_TOL
