"""检查点：按卡牌 ID 和原型名对齐存盘、读盘、装载。"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import torch

from . import samples as S
from .heads import HEAD_SETS, head_set_name
from .model import Net

# ---- 检查点 ---------------------------------------------------------------------------------

def save_model(model: Net, path, card_ids, arch_names, **extra) -> None:
    """检查点按 ID 存：card_ids 是卡牌身份嵌入和 seen 的行次序，arch_names 是原型嵌入的行次序。
    结构常数（宽、层数、注意力头数、画像长度、路线类数）、头集和训练过的头名也存；extra 是训练器添的
    （路线聚类、切分规则、权重、训练记录）。"""
    torch.save({"state": model.state_dict(), "card_ids": list(card_ids), "arch_names": list(arch_names),
                "vocab": len(card_ids), "decks": model.deck.num_embeddings - 1, "profiles": model.profiles,
                "route_classes": model.route.out_features, "dim": model.dim, "heads": model.blocks[0].heads,
                "layers": len(model.blocks), "head_set": head_set_name(model.heads), "trained": sorted(model.heads),
                **extra}, path)


def read_checkpoint(path) -> dict:
    return torch.load(path, map_location="cpu", weights_only=False)


def load_model(path, device, card_ids=None, arch_names=None, heads=None) -> Net:
    """读检查点。card_ids / arch_names 给了就按卡牌 ID、按原型名对齐：两边都有的行照搬，新卡和原型是网络自己的
    小初值行（seen 是 0），检查点有而新词表没有的卡行留在 model.carried、原型行留在 model.carried_arch 里。
    不给就按存盘时的词表原样读。heads 给了就只算这些头，不给用检查点里训练过的头（trained）。
    指针网络之前的检查点（没有 route_classes）和没有卡牌 ID 的在这里就报错，不会错着读。"""
    saved = read_checkpoint(path)
    saved_ids = saved.get("card_ids")
    if saved_ids is None:
        raise ValueError(f"{path}: the checkpoint carries no card IDs (it was saved before format 3); it cannot be loaded by ID")
    if "route_classes" not in saved:
        raise ValueError(f"{path}: the checkpoint has no route_classes (it predates the pointer network and cannot be loaded)")
    saved_arch = saved.get("arch_names")
    sizes = dict(dim=saved["dim"], heads=saved["heads"], layers=saved["layers"],
                 profiles=saved.get("profiles", S.PROFILE_LEN), route_classes=saved["route_classes"])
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
    model = Net(len(ids), decks=decks, **sizes).to(device)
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
    model.load_state_dict(state)
    model.set_heads(heads or trained)
    return model.eval()
