"""卡面效果索引和单触发声明。识别失败的卡交给手写实现。"""
from __future__ import annotations

from dataclasses import dataclass

from league.cardgen import generate


# 触发点、操作、目标。目标依卡面选择时由提取器提供。
SHAPES = {
    "battlecry-deal-damage": ("battlecry", "damage", "pool"),
    "deathrattle-deal-damage": ("deathrattle", "damage", "pool"),
    "battlecry-draw-n": ("battlecry", "draw", "controller"),
    "battlecry-summon-n": ("battlecry", "summon", "own_board"),
    "deathrattle-summon": ("deathrattle", "summon", "own_board"),
    "battlecry-buff": ("battlecry", "buff", "friendly_minions"),
    "spell-deal-damage": ("cast", "damage", "target"),
    "minion-keywords": ("static", "keywords", "self"),
}


@dataclass(frozen=True)
class Effect:
    trigger: str
    operation: str
    selector: str
    arguments: tuple[tuple[str, str], ...]

    def family(self) -> tuple:
        # 伤害量、数量和身材是可变参数。法强倍率和关键词不同不能当作同形。
        params = dict(self.arguments)
        return self.trigger, self.operation, self.selector, params.get("spell_damage"), params.get("keywords")

    def compile(self, cid: str, facts: dict, *, auxiliary: str | None = None) -> dict:
        """把声明编成现有生成器的规格。独立复核源表，拒绝错误目标或卡文。"""
        params = dict(self.arguments)
        if len(params) != len(self.arguments):
            raise ValueError("duplicate effect arguments")
        for name, (trigger, operation, selector) in SHAPES.items():
            if (trigger, operation) != (self.trigger, self.operation):
                continue
            if selector in ("pool", "target"):
                if selector in params:
                    raise ValueError("duplicate selector")
                if selector == "pool" and not self.selector.startswith("random_"):
                    raise ValueError("random pool required")
                params[selector] = self.selector.removeprefix("random_") if selector == "pool" else self.selector
            elif selector != self.selector:
                break
            kind = generate.AUXILIARY.get(name)
            if kind:
                if not auxiliary:
                    raise ValueError(f"requires explicit {kind} ID")
                params[kind] = auxiliary
            elif auxiliary is not None:
                raise ValueError("unexpected auxiliary card")
            row = dict(id=cid, dbf=0, fp="", template=name, params=params)
            prepared, reason = generate.prepare_card(row, facts)
            if prepared is None:
                raise ValueError(reason)
            return prepared
        raise ValueError("unsupported trigger, operation or selector")


def analyze(source: dict) -> Effect | None:
    """仅完整解析单一效果。相似性是读代码的线索，不表示已经实现。"""
    for template, (trigger, operation, selector) in SHAPES.items():
        if source.get("type") != ("SPELL" if trigger == "cast" else "MINION"):
            continue
        params = generate.extract_text_params(source.get("text", ""), template)
        if not params:
            continue
        if selector == "pool":
            target = "random_" + params.pop(selector)
            # 保留选择方式，编译时还原为生成器的池名。
        else:
            target = params.pop(selector, selector)
        if "keywords" in params:
            params["keywords"] = ",".join(sorted(params["keywords"].split(",")))
        return Effect(trigger, operation, target, tuple(sorted(params.items())))
    return None


def spec_line(prepared: dict) -> str:
    params = ";".join(f"{key}={value}" for key, value in sorted(prepared["params"].items()))
    return "\t".join((prepared["id"], str(prepared["dbf"]), prepared["fp"], prepared["template"], params))
