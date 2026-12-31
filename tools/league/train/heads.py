"""头集表：头集名字 → 头的名字清单 → 每个头的损失权重默认值 → 导出的 outputs 顺序。

表是唯一的定义处：模型（Net、export）、训练（loss_of）、评估（acceptance 认哪些头集）和读检查点/ONNX 元数据的
地方都从这里取。头有两个名字：训练侧的名字（HEADS 里的 value、policy…）和它的输出名（HEAD_OUTPUTS，policy 的输出是
logits）。显式头集（头名加号相连，例如摘了路线头的六头）没有自己的条目：它由 head_set_arg 拆成头名，输出次序照
OUTPUTS 筛出组里的头。
"""
from __future__ import annotations

HEADS = ("value", "policy", "keep", "belief", "win_now", "lose_soon", "route")
ALL_HEADS = (*HEADS, "horizon")
PLAN = ("value", "policy", "belief", "horizon")
HEAD_OUTPUTS = {"horizon": "horizon", "policy": "logits", "value": "value", "win_now": "win_now", "lose_soon": "lose_soon", "keep": "keep",
                "belief": "belief", "route": "route"}

# 头集表：头集名字 → {heads：头名（训练侧的次序）, weights：每个头的默认损失权重,
# outputs：导出 ONNX 的输出次序（含不学的 unseen）}
HEAD_TABLE = {
    "value": {
        "heads": ("value",),
        "weights": {"value": 1.0},
        "outputs": ("value", "unseen"),
    },
    "v1": {
        "heads": ("value", "policy", "keep"),
        "weights": {"value": 1.0, "policy": 1.0, "keep": 1.0},
        "outputs": ("logits", "value", "keep", "unseen"),
    },
    "v2": {
        "heads": ("value", "policy", "keep", "win_now", "lose_soon", "route", "belief"),
        "weights": {"value": 1.0, "policy": 1.0, "keep": 1.0, "belief": 0.5, "win_now": 0.3, "lose_soon": 0.3, "route": 0.3},
        "outputs": ("logits", "value", "win_now", "lose_soon", "keep", "belief", "route", "unseen"),
    },
}
HEAD_SETS = {name: spec["heads"] for name, spec in HEAD_TABLE.items()}
OUTPUTS = HEAD_TABLE["v2"]["outputs"]          # 全部输出的次序；显式头集照它筛
DEFAULT_WEIGHTS = dict(HEAD_TABLE["v2"]["weights"])   # 七个头的默认损失权重（v2 带着全部七个头）


ALL_WEIGHTS = {**DEFAULT_WEIGHTS, "horizon": 0.25}


def head_set_arg(text: str) -> tuple:
    """--heads 的写法：头集的名字（value、v1、v2、plan），或者加号隔开的头名（value+belief 这样的组合）。"""
    if text == "plan":
        return PLAN
    if text in HEAD_TABLE:
        return HEAD_SETS[text]
    names = tuple(part.strip() for part in text.split("+") if part.strip())
    unknown = [name for name in names if name not in HEAD_OUTPUTS]
    if not names or unknown:
        raise ValueError(f"unknown heads {text!r}: a head set is one of plan, {', '.join(HEAD_TABLE)}, or head names joined by '+'"
                         f" out of {', '.join(HEAD_OUTPUTS)}")
    return names


def head_set_name(heads) -> str:
    """一套头的名字：HEAD_SETS 里的那一个（value、v1、v2、plan）；不是其中任何一个（比如摘掉了路线头的 v2）就是头名加号相连。
    检查点的 head_set、ONNX 元数据的 head_set 和评估表里的 head_set 都是它。"""
    wanted = frozenset(heads)
    if wanted == frozenset(PLAN):
        return "plan"
    for name, members in HEAD_SETS.items():
        if frozenset(members) == wanted:
            return name
    return "+".join(sorted(wanted))


def outputs_for(heads) -> tuple:
    """保留 v2 输出顺序，可选的 horizon 放在 unseen 之前。"""
    wanted = {HEAD_OUTPUTS[name] for name in heads}
    return tuple(name for name in (*OUTPUTS[:-1], "horizon", "unseen") if name == "unseen" or name in wanted)


# 12-16 第 8 节五条验收线量得到的头（路线头在评估表单列，不在五条线里）。
ACCEPTANCE_HEADS = ("value", "win_now", "lose_soon")


def acceptance_eligible(head_set: str) -> bool:
    """这套头集判不判五条验收线：v2 本身，或者显式头集里带着五条线量的头（v2 摘掉路线头的那六头）。
    V、v1 没有终结/威胁头，不判。"""
    try:
        return set(ACCEPTANCE_HEADS) <= set(head_set_arg(head_set))
    except ValueError:
        return False


for _name, _spec in HEAD_TABLE.items():
    if _spec["outputs"] != outputs_for(_spec["heads"]):
        raise RuntimeError(f"heads.py: the outputs of {_name} do not follow OUTPUTS")
    if set(_spec["weights"]) != set(_spec["heads"]):
        raise RuntimeError(f"heads.py: every head set needs a default weight for exactly its heads ({_name})")
if set(DEFAULT_WEIGHTS) != set(HEADS):
    raise RuntimeError("heads.py: the default weights do not cover every head")
