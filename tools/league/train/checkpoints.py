"""检查点：按卡牌 ID 和原型名对齐存盘、读盘、装载。"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import torch

from . import samples as S
from .heads import HEAD_SETS, head_set_name
from .model import VALUE_BINS, VALUE_GAMMA, VALUE_PROBE_TOL, Net

# ---- 检查点 ---------------------------------------------------------------------------------

def save_model(model: Net, path, card_ids, arch_names, **extra) -> None:
    """检查点按 ID 存：card_ids 是卡牌身份嵌入和 seen 的行次序，arch_names 是原型嵌入的行次序。
    结构常数（宽、层数、注意力头数、画像长度、路线类数、value 头的格数）、头集和训练过的头名也存；extra 是训练器添的
    （路线聚类、切分规则、权重、训练记录）。value_bins 是 round-6 起才有的键：旧检查点没有它，读的时候按标量头（1）算。"""
    torch.save({"state": model.state_dict(), "card_ids": list(card_ids), "arch_names": list(arch_names),
                "vocab": len(card_ids), "decks": model.deck.num_embeddings - 1, "profiles": model.profiles,
                "route_classes": model.route.out_features, "dim": model.dim, "heads": model.blocks[0].heads,
                "layers": len(model.blocks), "head_set": head_set_name(model.heads), "trained": sorted(model.heads),
                "value_bins": int(model.value_bins),
                **extra}, path)


def read_checkpoint(path) -> dict:
    return torch.load(path, map_location="cpu", weights_only=False)


def load_model(path, device, card_ids=None, arch_names=None, heads=None, probe=None, value_bins=None,
               gamma: float = VALUE_GAMMA) -> Net:
    """读检查点。card_ids / arch_names 给了就按卡牌 ID、按原型名对齐：两边都有的行照搬，新卡和原型是网络自己的
    小初值行（seen 是 0），检查点有而新词表没有的卡行留在 model.carried、原型行留在 model.carried_arch 里。
    不给就按存盘时的词表原样读。heads 给了就只算这些头，不给用检查点里训练过的头（trained）。
    指针网络之前的检查点（没有 route_classes）和没有卡牌 ID 的在这里就报错，不会错着读。
    value 头的形状迁移（round-6 的 two-hot，只发生在按 ID 对齐这一条路上）：旧检查点没有 value_bins（标量头、
    末层 [1,dim]），调用方给了 value_bins（fit 传现在的 VALUE_BINS）就升到那个格数建新网络——先在 state dict
    里改尾层形状再 strict 装载：weight 每行 = γ·s_b 乘旧的 [1,dim] 行（logits_b = γ·s_b·z，z=0 时期望 0.5，单调性靠 γ）、
    bias_b = γ·(s_b−0.5)·b_old（softmax 里常数项不变，等价于 γ·s_b·z_old）。不给 value_bins 就按存盘形状建，evaluate、
    parity、export 的缺省路径和过去逐位一致。probe 是一小批决定的原样输入（13 个张量）：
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
        with torch.no_grad():
            old_value = dict(zip(old.output_names, old(**probe)))["value"]
            new_value = dict(zip(model.output_names, model(**probe)))["value"]
            delta = float((new_value - old_value).abs().mean())
        model.value_init["mean_abs_delta"] = delta
        if delta >= VALUE_PROBE_TOL:
            # 降级：只带主干，value 尾层零初始化——softmax(0) 在支持点上均匀，期望 E≡0.5。
            with torch.no_grad():
                model.value[tail].weight.zero_()
                model.value[tail].bias.zero_()
            model.value_init["path"] = "downgraded"
    model.set_heads(heads or trained)
    return model.eval()
