"""Spec 驱动的 League 卡文件及逐卡 proof 生成器。

用法：
  python -I -B tools/league/cardgen/generate.py --spec <file> --out-root <repo根> [--only <id>]...

spec 格式（TSV；`#` 开头是注释行，空行忽略；params 是 `key=value` 分号串）：
  id\\tdbfId\\tfp\\ttemplate\\tparams
  id        卡牌 ID（如 REV_845）。
  dbfId     0 表示取公开定义的 dbf；显式值必须匹配。
  fp        留空自动取公开定义的指纹，定义无 fp 时省略 Version；显式值必须匹配。
  template  模板名，见下。
  params    模板参数，见下。英文卡面必须完整匹配模板，显式参数必须与卡面及定义一致。

模板库（复杂度上限：单触发、无条件分叉；发现/抉择/连击/条件战吼是道 2 和手写的活）：
  battlecry-deal-damage    战吼随机对一个敌人造成 N 点伤害。params: damage=N;pool=enemy|enemy_minion
  battlecry-summon-n       战吼召唤 N 个 <token>。params: token=<id>;count=N;token_dbf=<n>;token_fp=<fp|->;token_stats=<atk>/<health>
                           token 必须已有定义行。衍生卡的 dbf/fp 可由定义自动填入。
  battlecry-draw-n         战吼抽 N 张牌。params: count=N
  battlecry-buff           战吼使你的随从获得 +A/+H（经附魔 <id>e）。params: attack=A;health=H;enchant=<id>e;enchant_dbf=<n>;enchant_fp=<fp|->
  deathrattle-summon       亡语召唤 N 个 <token>（SummonSide.DEATHRATTLE）。params 同 battlecry-summon-n
  deathrattle-deal-damage  亡语随机对一个敌人造成 N 点伤害。params: damage=N;pool=enemy|enemy_minion
  spell-deal-damage        法术对目标造成 N 点伤害（REQ_TARGET_TO_PLAY）。params: damage=N;spell_damage=0|1;target=any|minion
  minion-keywords          纯关键词随从（关键词在定义标签里，本体只 Implemented）。params: keywords=taunt,divine_shield

任务形状只抄引擎里读过的真实单卡文件（随机敌人伤害 = AV_704/RLK_029，召唤 = DMF_533/BT_024，
附魔 = AV_338e，目标法术伤害 = DEEP_024/Deathknight），不发明 API。
每张主卡及其衍生卡各有一个引擎文件和一个 proof，整组通过预检后才写盘。
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools"))
from league.card_index import behavior_pin, definitions, registration_sites  # noqa: E402

ENGINE_DIR = Path("engine/SabberStoneCore/src/CardSets/Client/Sets/League")
PROOF_DIR = Path("tests/league/Cards")
NAMESPACE = "SabberStoneCore.CardSets.Client.Sets.League"

KEYWORD_TAGS = {
    "poisonous": "POISONOUS", "reborn": "REBORN",
    "spellproof": "CANT_BE_TARGETED_BY_SPELLS", "powerproof": "CANT_BE_TARGETED_BY_HERO_POWERS",
    "taunt": "TAUNT", "divine_shield": "DIVINE_SHIELD", "charge": "CHARGE",
    "rush": "RUSH", "stealth": "STEALTH", "lifesteal": "LIFESTEAL", "windfury": "WINDFURY",
}
NUM_WORDS = {"a": 1, "an": 1, "one": 1, "two": 2, "three": 3, "four": 4, "five": 5}
CARD_ID = re.compile(r"[A-Za-z0-9_]+")
DECIMAL = re.compile(r"[0-9]+")
INT_MAX = 2**31 - 1
TYPE_IDS = {"MINION": 4, "SPELL": 5, "ENCHANTMENT": 6}
KEYWORD_IDS = {
    "taunt": 190, "divine_shield": 194, "charge": 197, "rush": 791,
    "stealth": 191, "lifesteal": 685, "windfury": 189, "poisonous": 363,
    "reborn": 1085, "spellproof": 311, "powerproof": 332,
}
KEYWORD_TEXT = {key.replace("_", " "): key for key in KEYWORD_TAGS}
KEYWORD_TEXT.update({"elusive": "spellproof,powerproof"})

TEMPLATES = (
    "battlecry-deal-damage", "battlecry-summon-n", "battlecry-draw-n", "battlecry-buff",
    "deathrattle-summon", "deathrattle-deal-damage", "spell-deal-damage", "minion-keywords",
)

# 任务树形状（与读过的真实单卡文件逐字同形）；__X__ 由 render_body 替换。
TREE_DEAL_RANDOM = (
    "ComplexTask.Create(\n"
    "                    new RandomTask(1, __POOL__),\n"
    "                    new DamageTask(__N__, EntityType.STACK))"
)
TREE_SUMMON = (
    "ComplexTask.Conditional(\n"
    "                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),\n"
    "                    new SummonTask(\"__TOKEN__\", __N__, __SIDE__))"
)

# 模板 → Power 里的任务槽位。
TASK_SLOT = {
    "battlecry-deal-damage": "PowerTask",
    "battlecry-summon-n": "PowerTask",
    "battlecry-draw-n": "PowerTask",
    "battlecry-buff": "PowerTask",
    "deathrattle-summon": "DeathrattleTask",
    "deathrattle-deal-damage": "DeathrattleTask",
    "spell-deal-damage": "PowerTask",
}

# 模板 → proof 要断言的定义标签（机械可推导的部分）。
TEMPLATE_TAGS = {
    "battlecry-deal-damage": ["BATTLECRY"],
    "battlecry-summon-n": ["BATTLECRY"],
    "battlecry-draw-n": ["BATTLECRY"],
    "battlecry-buff": ["BATTLECRY"],
    "deathrattle-summon": ["DEATHRATTLE"],
    "deathrattle-deal-damage": ["DEATHRATTLE"],
}

REQUIRED_PARAMS = {
    "battlecry-deal-damage": ("damage",),
    "deathrattle-deal-damage": ("damage",),
    "battlecry-draw-n": ("count",),
    "battlecry-summon-n": ("token", "count", "token_dbf"),
    "deathrattle-summon": ("token", "count", "token_dbf"),
    "battlecry-buff": ("attack", "health", "enchant", "enchant_dbf"),
    "spell-deal-damage": ("damage", "target"),
    "minion-keywords": ("keywords",),
}

OPTIONAL_PARAMS = {
    "battlecry-deal-damage": ("pool",),
    "deathrattle-deal-damage": ("pool",),
    "battlecry-summon-n": ("token_fp", "token_stats"),
    "deathrattle-summon": ("token_fp", "token_stats"),
    "battlecry-buff": ("enchant_fp",),
    "spell-deal-damage": ("spell_damage",),
}

# 每个模板至多生成一种衍生牌。衍生牌身份仍由公开定义给出。
AUXILIARY = {
    "battlecry-summon-n": "token",
    "deathrattle-summon": "token",
    "battlecry-buff": "enchant",
}

USINGS = {
    "battlecry-deal-damage": ["SabberStoneCore.Enchants", "SabberStoneCore.Model", "SabberStoneCore.Tasks", "SabberStoneCore.Tasks.SimpleTasks"],
    "deathrattle-deal-damage": ["SabberStoneCore.Enchants", "SabberStoneCore.Model", "SabberStoneCore.Tasks", "SabberStoneCore.Tasks.SimpleTasks"],
    "battlecry-summon-n": ["SabberStoneCore.Conditions", "SabberStoneCore.Enchants", "SabberStoneCore.Model", "SabberStoneCore.Tasks", "SabberStoneCore.Tasks.SimpleTasks"],
    "deathrattle-summon": ["SabberStoneCore.Conditions", "SabberStoneCore.Enchants", "SabberStoneCore.Model", "SabberStoneCore.Tasks", "SabberStoneCore.Tasks.SimpleTasks"],
    "battlecry-draw-n": ["SabberStoneCore.Model", "SabberStoneCore.Tasks.SimpleTasks"],
    "battlecry-buff": ["SabberStoneCore.Enchants", "SabberStoneCore.Model", "SabberStoneCore.Tasks.SimpleTasks"],
    "spell-deal-damage": ["System.Collections.Generic", "SabberStoneCore.Enchants", "SabberStoneCore.Enums", "SabberStoneCore.Model", "SabberStoneCore.Tasks.SimpleTasks"],
    "minion-keywords": ["SabberStoneCore.Model"],
}

# ---------------------------------------------------------------- spec 解析

def parse_params(raw: str) -> dict:
    """`a=1;b=2` → dict；空串 → {}。"""
    out = {}
    for item in (raw or "").split(";"):
        item = item.strip()
        if not item:
            continue
        key, separator, value = item.partition("=")
        key = key.strip()
        if not separator or not re.fullmatch(r"[a-z][a-z_]*", key) or key in out:
            raise ValueError(f"invalid or repeated parameter {key!r}")
        out[key] = value.strip()
    return out


def int_literal(value: str, minimum: int = 0) -> bool:
    return (isinstance(value, str) and len(value) <= 10 and DECIMAL.fullmatch(value) is not None
            and minimum <= int(value) <= INT_MAX)


def parse_spec(path: Path) -> list:
    """读 spec TSV → [{'id','dbf','fp','template','params'}]，跳过注释行与空行；坏行抛 ValueError。"""
    rows = []
    for lineno, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) != 5:
            raise ValueError(f"{path}:{lineno}: expected 5 TSV fields, got {len(parts)}: {line[:60]!r}")
        cid, dbf, fp, template, params = (p.strip() for p in parts)
        if not CARD_ID.fullmatch(cid):
            raise ValueError(f"{path}:{lineno}: bad card id {cid!r}")
        if not int_literal(dbf):
            raise ValueError(f"{path}:{lineno}: dbfId must be a nonnegative C# int, got {dbf!r}")
        try:
            parsed = parse_params(params)
        except ValueError as exc:
            raise ValueError(f"{path}:{lineno}: {exc}") from exc
        rows.append({"id": cid, "dbf": int(dbf), "fp": fp, "template": template, "params": parsed})
    return rows


# ---------------------------------------------------------------- 文本参数抽取（best-effort）

def clean_text(text: str) -> str:
    """卡面文字去标签、并折行，供抽取与注释使用。"""
    return re.sub(r"\s+", " ", (text or "").replace("[x]", "").replace("<b>", "").replace("</b>", "")
                  .replace("<i>", "").replace("</i>", "").replace("\n", " ")).strip()


def extract_text_params(text: str, template: str) -> dict:
    """英文卡面完整匹配模板时提取参数，无法表达的卡面返回空映射。"""
    if template == "minion-keywords":
        words = [clean_text(line).rstrip(".").lower()
                 for line in re.split(r"\\n|[\n,]", text or "")]
        if all(not word or word in KEYWORD_TEXT for word in words):
            keywords = [KEYWORD_TEXT[word] for word in words if word]
            return {"keywords": ",".join(keywords) or "none"}
        return {}
    text = clean_text(text)
    trigger = "Battlecry" if template.startswith("battlecry-") else "Deathrattle"
    if template in ("battlecry-deal-damage", "deathrattle-deal-damage"):
        m = re.fullmatch(rf"{trigger}: Deal (?:[$#])?([0-9]+) damage to a random enemy( minion)?\.?", text)
        if m:
            return {"damage": m[1], "pool": "enemy_minion" if m[2] else "enemy"}
    elif template == "battlecry-draw-n":
        m = re.fullmatch(r"Battlecry: Draw (a|an|one|two|three|four|five|[0-9]+) cards?\.?", text)
        if m:
            return {"count": str(NUM_WORDS.get(m[1], m[1]))}
    elif template == "battlecry-buff":
        m = re.fullmatch(r"Battlecry: Give your minions \+([0-9]+)/\+([0-9]+)\.?", text)
        if m:
            return {"attack": m[1], "health": m[2]}
    elif template in ("battlecry-summon-n", "deathrattle-summon"):
        m = summon_match(text, trigger)
        if m:
            return {"count": str(NUM_WORDS.get(m[1], m[1]))}
    elif template == "spell-deal-damage":
        m = re.fullmatch(r"Deal ([$#]?)([0-9]+) damage( to a minion)?\.?", text)
        if m:
            return {"damage": m[2], "target": "minion" if m[3] else "any",
                    "spell_damage": "1" if m[1] == "$" else "0"}
    return {}


def summon_match(text: str, trigger: str):
    # 大写开头的名称形状先排除普通名词修饰语，再由衍生牌定义确认身份。
    return re.fullmatch(
        rf"{trigger}: Summon (a|an|one|two|three|four|five|[0-9]+) "
        r"(?:([0-9]+/[0-9]+) )?([A-Z][A-Za-z'’-]*(?: [A-Z][A-Za-z'’-]*)*)\.?", text)


def fill_params(row: dict, en_text: str) -> tuple:
    """补齐卡面可推导的参数，并记录来源。"""
    params = dict(row["params"])
    notes = []
    for key, value in extract_text_params(en_text, row["template"]).items():
        if key not in params:
            params[key] = value
            notes.append(f"{key}={value} (from card text)")
    return params, notes


# ---------------------------------------------------------------- facts（只读）

def load_facts(root: Path) -> dict:
    """facts 只读装载：wild 行、引擎基础卡文件行、中英卡表。文件缺失按空表处理（缺数据就跳过）。"""
    def _json(path: Path, default):
        try:
            return json.loads(path.read_text(encoding="utf-8"))
        except OSError:
            return default
    index = definitions(base=root / "facts/violet-hold-2026-09.json", wild=root / "facts/league/wild.json")
    wild_rows, base_rows = {}, {}
    for cid, (source, row) in index.items():
        target = wild_rows if source.startswith("wild") else base_rows
        target[cid] = row
    en = {r.get("id"): r for r in _json(root / "facts/league/source/cards.en.json", []) if isinstance(r, dict)}
    zh = {r.get("id"): r for r in _json(root / "facts/league/source/cards.zh.json", []) if isinstance(r, dict)}
    return {"wild": wild_rows, "base": base_rows, "en": en, "zh": zh}


def cs_string(text: str) -> str:
    """文本进 C# 字符串字面量的转义。"""
    return (text or "").replace("\\", "\\\\").replace('"', '\\"')


# ---------------------------------------------------------------- 渲染

def class_name(cid: str) -> str:
    """重印卡与原卡可能同名，类名用卡牌 ID 区分。"""
    return "Card_" + cid


def check_params(template: str, params: dict) -> str | None:
    """参数齐不齐、值认不认得；不认得返回跳过原因。"""
    if template not in REQUIRED_PARAMS:
        return f"unknown template {template!r}"
    allowed = set(REQUIRED_PARAMS[template] + OPTIONAL_PARAMS.get(template, ()))
    unknown = set(params) - allowed
    if unknown:
        return f"unsupported params {sorted(unknown)}"
    missing = [k for k in REQUIRED_PARAMS.get(template, ()) if k not in params]
    if missing:
        return f"missing params {missing} (not extractable from card text)"
    for key in params:
        if not isinstance(params[key], str):
            return f"{key} must be a string"
        if key in ("count", "damage", "token_dbf", "enchant_dbf") and not int_literal(params[key], 1):
            return f"{key} must be a positive C# int"
        if key in ("attack", "health") and not int_literal(params[key]):
            return f"{key} must be a nonnegative C# int"
    for key in ("token", "enchant"):
        if key in params and not CARD_ID.fullmatch(params[key]):
            return f"invalid {key} id {params[key]!r}"
    if template == "battlecry-buff" and not (int(params["attack"]) or int(params["health"])):
        return "a buff must change at least one stat"
    if template in ("battlecry-deal-damage", "deathrattle-deal-damage") and params.get("pool", "enemy") not in ("enemy", "enemy_minion"):
        return f"unsupported pool {params.get('pool')!r}"
    if template == "spell-deal-damage":
        if params.get("target") not in ("any", "minion"):
            return f"unsupported target {params.get('target')!r} (fixed-hero damage needs a human call)"
        if params.get("spell_damage", "0") not in ("0", "1"):
            return f"unsupported spell_damage {params.get('spell_damage')!r}"
    if template == "minion-keywords":
        keys = [k.strip() for k in params["keywords"].split(",")]
        if keys == ["none"]:
            return None
        bad = [k for k in keys if k not in KEYWORD_TAGS]
        if bad or len(keys) != len(set(keys)):
            return f"unknown or repeated keywords {params['keywords']!r}"
    if "token_stats" in params:
        stats = params["token_stats"].split("/")
        if len(stats) != 2 or not int_literal(stats[0]) or not int_literal(stats[1], 1):
            return "token_stats must be attack/health with nonnegative attack and positive health"
    return None


def render_body(template: str, params: dict) -> tuple:
    """渲染主卡 Configure 的行为体。衍生牌由独立文件渲染。"""
    error = check_params(template, params)
    if error:
        return None, None, error
    slot = TASK_SLOT.get(template)
    pad = " " * 12
    if template == "minion-keywords":
        if params["keywords"] == "none":
            return "", [], None
        kws = ", ".join(KEYWORD_TAGS[k.strip()] for k in params["keywords"].split(","))
        return f"{pad}// 关键词（{kws}）在定义标签里，本体只点亮 Implemented。", [], None
    if template in ("battlecry-deal-damage", "deathrattle-deal-damage"):
        pool = "EntityType.OP_MINIONS" if params.get("pool") == "enemy_minion" else "EntityType.ENEMIES"
        tree = TREE_DEAL_RANDOM.replace("__POOL__", pool).replace("__N__", params["damage"])
        body = f"{pad}card.Power = new Power {{\n{pad}    {slot} = {tree}\n{pad}}};"
        return body, [], None
    if template in ("battlecry-summon-n", "deathrattle-summon"):
        side = "SummonSide.DEATHRATTLE" if template == "deathrattle-summon" else "SummonSide.DEFAULT"
        tree = TREE_SUMMON.replace("__N__", params["count"]).replace("__SIDE__", side).replace("__TOKEN__", params["token"])
        body = f"{pad}card.Power = new Power {{\n{pad}    {slot} = {tree}\n{pad}}};"
        return body, [], None
    if template == "battlecry-draw-n":
        body = f"{pad}card.Power = new Power {{ {slot} = new DrawTask({params['count']}) }};"
        return body, [], None
    if template == "battlecry-buff":
        body = f"{pad}card.Power = new Power {{ {slot} = new AddEnchantmentTask(\"{params['enchant']}\", EntityType.MINIONS) }};"
        return body, [], None
    if template == "spell-deal-damage":
        spell_damage = ", true" if params.get("spell_damage") == "1" else ""
        reqs = "{ { PlayReq.REQ_TARGET_TO_PLAY, 0 } }"
        if params["target"] == "minion":
            reqs = "{ { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } }"
        body = (
            f"{pad}card.SetPlayRequirements(new Dictionary<PlayReq, int> {reqs});\n"
            f"{pad}card.Power = new Power {{ {slot} = new DamageTask({params['damage']}, EntityType.TARGET{spell_damage}) }};"
        )
        return body, [], None
    return None, None, f"template {template!r} has no renderer"


def definition_for(facts: dict, cid: str) -> dict:
    return facts.get("wild", {}).get(cid) or facts.get("base", {}).get(cid) or {}


def definition_identity(facts: dict, cid: str) -> tuple[int, str]:
    definition = definition_for(facts, cid)
    return definition.get("dbf") or definition.get("dbfId") or 0, behavior_pin(definition)


def valid_identity(facts: dict, cid: str, dbf: int, fp: str) -> bool:
    return (type(dbf) is int and 0 < dbf <= INT_MAX and isinstance(fp, str)
            and (re.fullmatch(r"[A-Za-z0-9]+", fp) is not None
                 or (fp == "" and cid not in facts.get("wild", {}))))


def keyword_tags_match(definition: dict, params: dict) -> bool:
    keys = set(params["keywords"].split(","))
    tags = dict(definition.get("tags") or {})
    actual = {key for key, tag in KEYWORD_IDS.items() if tags.get(tag)}
    return keys - {"none"} == actual


def prepare_card(row: dict, facts: dict) -> tuple:
    """用公开定义和完整英文卡面校验规格，返回独立的已解析行。"""
    template = row["template"]
    if template not in TEMPLATES:
        return None, f"unknown template {template!r}"
    cid, dbf, fp = row["id"], row["dbf"], row["fp"]
    if not isinstance(cid, str) or not CARD_ID.fullmatch(cid):
        return None, f"bad card id {cid!r}"
    definition = definition_for(facts, cid)
    if not definition:
        return None, "no definition row in wild.json or the engine base card file (pool it first)"
    actual, pin = definition_identity(facts, cid)
    if not valid_identity(facts, cid, actual, pin):
        return None, "invalid definition dbfId or behavior fingerprint"
    if type(dbf) is not int or dbf not in (0, actual):
        return None, f"dbfId mismatch: spec={dbf}, definition={actual}"
    if fp not in ("", pin):
        return None, f"fp mismatch: spec={fp}, definition={pin}"

    source = facts.get("en", {}).get(cid) or {}
    expected_type = "SPELL" if template == "spell-deal-damage" else "MINION"
    if not matches_type(source, definition, expected_type):
        return None, f"{template} requires a {expected_type} definition and English source"
    en_text = source.get("text") or ""
    extracted = extract_text_params(en_text, template)
    if not extracted:
        return None, "card text does not fully match the template"
    params, notes = fill_params(row, en_text)
    prepared = dict(row, dbf=actual, fp=pin, params=params)
    if not resolve_auxiliary(prepared, facts):
        return None, "missing, invalid or conflicting token/enchantment definition"
    error = check_params(template, params)
    if error:
        return None, error
    if "keywords" in params:
        params["keywords"] = ",".join(key.strip() for key in params["keywords"].split(","))
    for key in ("damage", "count", "attack", "health"):
        if key in params:
            params[key] = str(int(params[key]))
    for key, value in extracted.items():
        if key == "keywords":
            if set(value.split(",")) == set(params[key].split(",")):
                continue
        elif params[key] == value:
            continue
        return None, f"{key} conflicts with card text ({value})"

    tags = dict(definition.get("tags") or {})
    active = {name for name, tag in (("BATTLECRY", 218), ("DEATHRATTLE", 217)) if tags.get(tag)}
    expected_active = set(TEMPLATE_TAGS.get(template, ()))
    if active != expected_active:
        return None, "trigger tags disagree with the template"
    passive = set(KEYWORD_TAGS[key] for key in params.get("keywords", "").split(",") if key in KEYWORD_TAGS)
    source_mechanics = set(source.get("mechanics") or ())
    extra_mechanics = source_mechanics - expected_active - passive
    if "ELUSIVE" in extra_mechanics and {"spellproof", "powerproof"} <= set(params.get("keywords", "").split(",")):
        extra_mechanics.remove("ELUSIVE")
    if template == "spell-deal-damage" and params["spell_damage"] == "1":
        extra_mechanics.discard("AFFECTED_BY_SPELL_POWER")
    if extra_mechanics:
        return None, f"card has other mechanics: {sorted(extra_mechanics)}"
    if expected_type == "MINION" and not keyword_tags_match(definition, {"keywords": params.get("keywords", "none")}):
        return None, "definition keyword tags disagree with the card text"
    if template in AUXILIARY:
        error = validate_auxiliary(prepared, facts, en_text)
        if error:
            return None, error
    return prepared, notes


def matches_type(source: dict, definition: dict, expected: str) -> bool:
    type_id = dict(definition.get("tags") or {}).get(202)
    expected_id = TYPE_IDS[expected]
    return source.get("type") == expected and (type_id is None or type_id == expected_id)


def validate_auxiliary(row: dict, facts: dict, en_text: str) -> str | None:
    template, params = row["template"], row["params"]
    kind = AUXILIARY[template]
    cid = params[kind]
    source = facts.get("en", {}).get(cid) or {}
    definition = definition_for(facts, cid)
    expected = "MINION" if kind == "token" else "ENCHANTMENT"
    if not matches_type(source, definition, expected):
        return f"{kind} requires a {expected} definition and English source"
    tags = dict(definition.get("tags") or {})
    if source.get("collectible") or tags.get(321) or tags.get(217) or tags.get(218):
        return f"{kind} is collectible or has its own active effect"
    text = source.get("text") or ""
    if kind == "enchant":
        buff = f"+{params['attack']}/+{params['health']}"
        if clean_text(text).rstrip(".") != buff or source.get("mechanics") or tags.get(338):
            return "enchantment must grant exactly the stated stats"
        return None

    token_keywords = extract_text_params(text, "minion-keywords")
    if not token_keywords or not keyword_tags_match(definition, token_keywords):
        return "token has unsupported text or keyword tags"
    supported = {KEYWORD_TAGS[key] for key in token_keywords["keywords"].split(",") if key in KEYWORD_TAGS}
    if set(source.get("mechanics") or ()) - supported:
        return "token has other mechanics"
    trigger = "Battlecry" if template.startswith("battlecry-") else "Deathrattle"
    match = summon_match(clean_text(en_text), trigger)
    name = source.get("name", "")
    names = {name, name + "s", name + "es"}
    if name.endswith("y"):
        names.add(name[:-1] + "ies")
    if not name or match[3] not in names:
        return "summon text does not name the specified token"
    atk, health = tags.get(47, 0), tags.get(45, 0)
    if type(atk) is not int or type(health) is not int or not (0 <= atk <= INT_MAX and 0 < health <= INT_MAX):
        return "token definition has invalid stats"
    stats = f"{atk}/{health}"
    if any(value != stats for value in (match[2], params.get("token_stats")) if value is not None):
        return f"token stats conflict with definition ({stats})"
    return None


def engine_source(cid: str, dbf: int, fp: str, usages: list, body: str, header: str) -> str:
    usings = "\n".join(f"using {ns};" for ns in usages)
    attr = f'[LeagueCard("{cid}", {dbf}, Version = "{fp}")]' if fp else f'[LeagueCard("{cid}", {dbf})]'
    return (
        f"// {header}\n{usings}\n\n"
        f"namespace {NAMESPACE}\n{{\n"
        f"    internal static class {class_name(cid)}\n    {{\n"
        f"        {attr}\n"
        "        internal static void Configure(Card card)\n        {\n"
        "            card.Implemented = true;\n"
        + (f"{body}\n" if body else "")
        + "        }\n    }\n}\n"
    )


def render_prepared_engine(row: dict, facts: dict) -> str:
    template, cid, params = row["template"], row["id"], row["params"]
    body, _, _ = render_body(template, params)
    name = display_name(facts, cid)
    header = f"{name}（{cid}）由 LeagueCard 登记，行为取自卡面模板。"
    return engine_source(cid, row["dbf"], row["fp"], USINGS[template], body, header)


def render_engine_card(row: dict, facts: dict) -> tuple:
    """渲染主卡文件，返回文本和参数说明或拒绝原因。"""
    prepared, notes = prepare_card(row, facts)
    if prepared is None:
        return None, notes
    return render_prepared_engine(prepared, facts), notes


def render_auxiliary_engine(row: dict, facts: dict) -> str:
    kind = AUXILIARY[row["template"]]
    params = row["params"]
    cid = params[kind]
    dbf, fp = definition_identity(facts, cid)
    name = display_name(facts, cid)
    usages = ["SabberStoneCore.Model"]
    body = ""
    if kind == "enchant":
        usages = ["SabberStoneCore.Enchants", "SabberStoneCore.Model", "SabberStoneCore.Model.Effects"]
        body = ("            card.Power = new Power { Enchant = new Enchant("
                f"Effects.Attack_N({params['attack']}), Effects.Health_N({params['health']})) }};")
    return engine_source(cid, dbf, fp, usages, body, f"{name}（{cid}）由 {row['id']} 的效果生成。")


def display_name(facts: dict, cid: str) -> str:
    for language in ("zh", "en"):
        name = facts.get(language, {}).get(cid, {}).get("name")
        if name:
            return " ".join(name.split())
    return cid


# ---------------------------------------------------------------- proof

def render_proof(row: dict, facts: dict) -> str:
    """从已验证规格渲染主卡 proof，拒绝无法证明的规格。"""
    prepared, error = prepare_card(row, facts)
    if prepared is None:
        raise ValueError(error)
    error = proof_fact_error(prepared, facts)
    if error:
        raise ValueError(error)
    return render_prepared_proof(prepared, facts)


def proof_fact_error(row: dict, facts: dict) -> str | None:
    tags = dict(definition_for(facts, row["id"]).get("tags") or {})
    if ctype_of(facts, row["id"]) == "MINION" and tags.get(45, 0) == 0:
        return "minion proof requires positive health in the definition"
    for number in (45, 47, 48, 199, 203):
        value = tags.get(number, 0)
        if type(value) is not int or not 0 <= value <= INT_MAX:
            return f"invalid numeric definition tag {number}"
    return None


def proof_source(cid: str, facts: dict, ctype: str, tags: list, scenario: list[str]) -> str:
    numbers = render_numbers(cid, display_name(facts, cid), ctype, tags, facts)
    behavior = "".join(f"        {line}\n" for line in scenario)
    return (
        "using System.Linq;\n"
        "using SabberStoneCore.Enums;\n"
        "using SabberStoneCore.Model;\n"
        "using SabberStoneCore.Tasks;\n"
        "using SabberStoneCore.Tasks.SimpleTasks;\n\n"
        f"// {display_name(facts, cid)}（{cid}）的定义与结算结果。\n"
        f"internal static class {class_name(cid)}Proof\n{{\n"
        f'    private const string Id = "{cid}";\n\n'
        f'    [GroupProof("card-{cid}")]\n'
        "    internal static void Run()\n    {\n"
        "        MechanicProof.Registered(Id);\n"
        f"        Numbers();\n{behavior}    }}\n"
        f"{numbers}\n"
        "\n    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);\n}\n"
    )


def play_scenario(template: str, params: dict) -> list[str]:
    lines = ["var game = MechanicProof.NewGame();", "var p = game.Player1;",
             "MechanicProof.SetHand(p, Id);", "MechanicProof.Mana(p, 10);",
             "var played = MechanicProof.InHand(p, Id);",
             "p.TemporaryMana = System.Math.Max(0, played.Cost - p.RemainingMana);"]
    if template == "battlecry-buff":
        lines += [
            "var ally = LeagueCardsProof.Summon(p, MechanicProof.Wisp);",
            "var enemy = LeagueCardsProof.Summon(game.Player2, MechanicProof.Wisp);",
            "int attack = ally.AttackDamage, health = ally.Health;",
        ]
    if template == "battlecry-draw-n":
        lines.append("int deckCount = p.DeckZone.Count;")
    minion_target = params.get("target") == "minion" or params.get("pool") == "enemy_minion"
    damage = "damage" in params
    if damage:
        target = ("LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre)" if minion_target
                  else "game.Player2.Hero")
        lines.append(f"var target = {target};")
    if template == "spell-deal-damage":
        lines.append("p.Hero[GameTag.SPELLPOWER] = 1;")
    argument = ", target" if template == "spell-deal-damage" else ""
    lines.append(f"MechanicProof.Play(p, played{argument});")
    if template.startswith("deathrattle-"):
        lines += ["var body = p.BoardZone[0];", "MechanicProof.Damage(game, body, body.Health);"]
    if damage:
        amount = min(INT_MAX, int(params["damage"]) + int(params.get("spell_damage", "0")))
        lines.append(f'Check(target.Damage == {amount}, "the intended enemy takes the stated damage");')
    elif template == "battlecry-draw-n":
        count = params["count"]
        lines.append(f'Check(p.DeckZone.Count == System.Math.Max(0, deckCount - {count}), "draws cards from the deck");')
    elif template in ("battlecry-summon-n", "deathrattle-summon"):
        limit = 7 if template == "deathrattle-summon" else 6
        count = min(int(params["count"]), limit)
        lines.append(f'Check(p.BoardZone.Count(m => m.Card.Id == "{params["token"]}") == {count}, "summons the stated tokens");')
    elif template == "battlecry-buff":
        lines += enchant_result("ally", f'"{params["enchant"]}"', params)
        lines.append('Check(enemy.AttackDamage == attack && enemy.Health == health, "the opposing minion stays unchanged");')
    elif template == "minion-keywords":
        lines += ["var body = p.BoardZone[0];", *minion_result(params["keywords"])]
    return lines


def minion_result(keywords: str) -> list[str]:
    tags = [KEYWORD_TAGS[key] for key in keywords.split(",") if key != "none"]
    checks = ["body.Card.Id == Id", "body.AttackDamage == body.Card[GameTag.ATK]",
              "body.Health == body.Card[GameTag.HEALTH]"]
    checks.extend(f"body[GameTag.{tag}] == 1" for tag in tags)
    return [f'Check({" && ".join(checks)}, "minion in play");']


def enchant_result(entity: str, enchant: str, params: dict) -> list[str]:
    return [
        f'Check({entity}.AppliedEnchantments?.Any(e => e.Card.Id == {enchant}) == true, "the enchantment is attached");',
        f'Check({entity}.AttackDamage == attack + {params["attack"]} && {entity}.Health == health + {params["health"]}, "the enchantment adds the stated stats");',
    ]


def render_prepared_proof(row: dict, facts: dict) -> str:
    cid, template, params = row["id"], row["template"], row["params"]
    tags = list(TEMPLATE_TAGS.get(template, ()))
    tags.extend(KEYWORD_TAGS[key] for key in params.get("keywords", "").split(",") if key in KEYWORD_TAGS)
    return proof_source(cid, facts, ctype_of(facts, cid), tags, play_scenario(template, params))


def render_auxiliary_proof(row: dict, facts: dict) -> str:
    kind = AUXILIARY[row["template"]]
    params = row["params"]
    cid = params[kind]
    scenario = ["var game = MechanicProof.NewGame();", "var p = game.Player1;"]
    if kind == "token":
        source = facts["en"][cid]
        keywords = extract_text_params(source.get("text", ""), "minion-keywords")["keywords"]
        tags = [KEYWORD_TAGS[key] for key in keywords.split(",") if key in KEYWORD_TAGS]
        scenario += ["var body = LeagueCardsProof.Summon(p, Id);", *minion_result(keywords)]
    else:
        tags = []
        scenario += [
            "var body = LeagueCardsProof.Summon(p, MechanicProof.Wisp);",
            "int attack = body.AttackDamage, health = body.Health;",
            "new AddEnchantmentTask(Id, EntityType.SOURCE).Process(game, p, body, null);",
            *enchant_result("body", "Id", params),
        ]
    return proof_source(cid, facts, ctype_of(facts, cid), tags, scenario)


def ctype_of(facts: dict, cid: str) -> str:
    row = facts.get("en", {}).get(cid) or facts.get("zh", {}).get(cid) or {}
    return (row.get("type") or "").upper()


def render_numbers(cid: str, name: str, ctype: str, tags: list, facts: dict) -> str:
    """将定义行中的数值和模板所需标签写入断言。"""
    definition = definition_for(facts, cid)
    tags_dict = dict(definition.get("tags") or {})
    cost, atk, health = tags_dict.get(48), tags_dict.get(47), tags_dict.get(45)
    if ctype not in TYPE_IDS:
        raise ValueError(f"unsupported proof type {ctype!r}")
    parts = [f"card.Type == CardType.{ctype}"]
    if ctype == "MINION" and type(atk) is int and type(health) is int:
        parts.append(f"card[GameTag.ATK] == {atk} && card[GameTag.HEALTH] == {health}")
    dbf, _ = definition_identity(facts, cid)
    parts.append(f"card.AssetId == {dbf}")
    if type(cost) is int:
        parts.append(f"card.Cost == {cost}")
    for tag, member in ((199, "Class"), (203, "Rarity")):
        if type(tags_dict.get(tag)) is int:
            parts.append(f"(int)card.{member} == {tags_dict[tag]}")
    if tags_dict.get(321):
        parts.append("card.Collectible")
    parts += [f"card[GameTag.{t}] == 1" for t in tags]
    joined = " && ".join(parts)
    return (
        "\n"
        "    private static void Numbers()\n"
        "    {\n"
        "        var card = Cards.FromId(Id);\n"
        f"        Check({joined},\n"
        f'            "{cs_string(name)} matches its definition");\n'
        "    }"
    )


# ---------------------------------------------------------------- CLI

def resolve_auxiliary(row: dict, facts: dict) -> bool:
    """主卡和随附登记共用定义索引，拒绝按过期 spec 写入另一张卡的身份。"""
    params = row["params"]
    kind = AUXILIARY.get(row["template"])
    if not kind:
        return "token" not in params and "enchant" not in params
    cid = params.get(kind, "")
    if not isinstance(cid, str) or not CARD_ID.fullmatch(cid) or cid.casefold() == row["id"].casefold():
        return False
    dbf, fp = definition_identity(facts, cid)
    if not valid_identity(facts, cid, dbf, fp):
        return False
    pin = fp or "-"
    requested = params.get(kind + "_dbf", "0")
    if not int_literal(requested) or int(requested) not in (0, dbf) or params.get(kind + "_fp", pin) != pin:
        return False
    params.update({kind + "_dbf": str(dbf), kind + "_fp": pin})
    return True


def plan_card_files(row: dict, facts: dict) -> tuple:
    """生成主卡和衍生牌的完整文件计划，供预检和 CLI 写盘共用。"""
    prepared, notes = prepare_card(row, facts)
    if not prepared:
        return None, notes
    error = proof_fact_error(prepared, facts)
    if error:
        return None, error
    filename = prepared["id"] + ".cs"
    files = {
        ENGINE_DIR / filename: render_prepared_engine(prepared, facts),
        PROOF_DIR / filename: render_prepared_proof(prepared, facts),
    }
    if prepared["template"] in AUXILIARY:
        kind = AUXILIARY[prepared["template"]]
        filename = prepared["params"][kind] + ".cs"
        files[ENGINE_DIR / filename] = render_auxiliary_engine(prepared, facts)
        files[PROOF_DIR / filename] = render_auxiliary_proof(prepared, facts)
    return files, notes


def write_card_files(root: Path, files: dict[Path, str]) -> None:
    """独占创建全部新文件，写入失败时只撤回本次创建的文件。"""
    created = []
    try:
        for relative, content in files.items():
            path = root / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            with path.open("x", encoding="utf-8", newline="\n") as handle:
                created.append(path)
                handle.write(content)
    except OSError:
        for path in reversed(created):
            path.unlink()
        raise


def file_conflict(root: Path, files: dict[Path, str], sites: dict, proof_ids: set[str]) -> str | None:
    for relative in files:
        path = root / relative
        cid = relative.stem
        if not path.resolve().is_relative_to(root):
            return f"{relative}: output resolves outside the repository"
        if path.exists() or path.is_symlink():
            return f"{relative} already exists (idempotent, not overwritten)"
        if path.parent.is_dir() and any(sibling.name.casefold() == path.name.casefold()
                                        for sibling in path.parent.iterdir()):
            return f"{relative} conflicts with an existing filename"
        if relative.parent == ENGINE_DIR and cid in sites:
            return f"duplicate registration {cid} {sites[cid]}"
        if relative.parent == PROOF_DIR and cid in proof_ids:
            return f"duplicate proof card-{cid}"
    return None


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="spec 驱动的 League 卡文件和逐卡 proof 生成器")
    parser.add_argument("--spec", required=True, help="spec TSV 路径")
    parser.add_argument("--out-root", required=True, help="仓库根（必须显式给，缺省拒绝写）")
    parser.add_argument("--only", action="append", default=[], help="只处理这些卡 ID（可重复）")
    args = parser.parse_args(argv)

    out_root = Path(args.out_root).resolve()
    if not (out_root / "engine").is_dir() or not (out_root / "tests").is_dir():
        print(f"refusing to write: {out_root} does not look like the repo root (no engine/ or tests/)")
        return 2

    try:
        rows = parse_spec(Path(args.spec))
        facts = load_facts(out_root)
    except (OSError, ValueError) as exc:
        print(f"refusing to write: {exc}", file=sys.stderr)
        return 2
    if args.only:
        wanted = set(args.only)
        rows = [r for r in rows if r["id"] in wanted]
    sites = registration_sites((out_root / ENGINE_DIR).parents[2])
    proof_pattern = re.compile(r'\[\s*GroupProof\s*\(([^)]*)\)')
    proof_ids = {cid for path in (out_root / "tests/league").rglob("*.cs")
                 for arguments in proof_pattern.findall(path.read_text(encoding="utf-8-sig"))
                 for cid in re.findall(r'"card-([A-Za-z0-9_]+)"', arguments)}
    written, skipped = 0, 0
    for row in rows:
        cid = row["id"]
        files, notes = plan_card_files(row, facts)
        conflict = file_conflict(out_root, files, sites, proof_ids) if files else notes
        if conflict:
            print(f"skip {cid}: {conflict}")
            skipped += 1
            continue
        try:
            write_card_files(out_root, files)
        except OSError as exc:
            print(f"skip {cid}: {exc}")
            skipped += 1
            continue
        for item in notes:
            print(f"{cid}: param {item}")
        for path in files:
            if path.parent == ENGINE_DIR:
                sites[path.stem] = [str(path)]
            else:
                proof_ids.add(path.stem)
            print(f"{cid}: wrote {path}")
        written += 1
    print(f"done: written={written} skipped={skipped} (every skip above carries its reason)")
    return 0


if __name__ == "__main__":
    # 捕获/管道下的 stdout 没有 reconfigure（unittest、pytest capture），有才调。
    reconf = getattr(sys.stdout, "reconfigure", None)
    if reconf is not None:
        reconf(encoding="utf-8")
    sys.exit(main())
