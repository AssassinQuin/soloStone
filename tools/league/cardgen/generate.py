"""Spec 驱动的 League 卡文件 + proof 骨架生成器（道 1：机械段模板，判断仍归代理）。

用法：
  python -I -B tools/league/cardgen/generate.py --spec <file> --out-root <repo根> [--only <id>]...

spec 格式（TSV；`#` 开头是注释行，空行忽略；params 是 `key=value` 分号串）：
  id\\tdbfId\\tfp\\ttemplate\\tparams
  id        卡牌 ID（如 REV_845）。
  dbfId     0 表示取公开定义的 dbf；显式值必须匹配。
  fp        留空自动取公开定义的指纹，定义无 fp 时省略 Version；显式值必须匹配。
  template  模板名，见下。
  params    模板参数，见下；缺的参数先从英文卡面文字 best-effort 抽取（extract_text_params，
            只认最直白句式），仍缺就跳过并打印原因——绝不猜着写。

模板库（复杂度上限：单触发、无条件分叉；发现/抉择/连击/条件战吼是道 2 和手写的活）：
  battlecry-deal-damage    战吼随机对一个敌人造成 N 点伤害。params: damage=N;pool=enemy|enemy_minion
  battlecry-summon-n       战吼召唤 N 个 <token>。params: token=<id>;count=N;token_dbf=<n>;token_fp=<fp|->;token_stats=<atk>/<health>
                           token 必须在引擎里已有定义行（token_dbf 给得出才有落点）。
  battlecry-draw-n         战吼抽 N 张牌。params: count=N
  battlecry-buff           战吼使你的随从获得 +A/+H（经附魔 <id>e）。params: attack=A;health=H;enchant=<id>e;enchant_dbf=<n>;enchant_fp=<fp|->
  deathrattle-summon       亡语召唤 N 个 <token>（SummonSide.DEATHRATTLE）。params 同 battlecry-summon-n
  deathrattle-deal-damage  亡语随机对一个敌人造成 N 点伤害。params: damage=N;pool=enemy|enemy_minion
  spell-deal-damage        法术对目标造成 N 点伤害（REQ_TARGET_TO_PLAY）。params: damage=N;spell_damage=0|1;target=any|minion
  minion-keywords          纯关键词随从（关键词在定义标签里，本体只 Implemented）。params: keywords=taunt,divine_shield

任务形状只抄引擎里读过的真实单卡文件（随机敌人伤害 = AV_704/RLK_029，召唤 = DMF_533/BT_024，
附魔 = AV_338e，目标法术伤害 = DEEP_024/Deathknight），不发明 API。
已存在的目标文件一律跳过不覆盖（幂等）；跳过的数量和原因逐条打印。
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools"))
from league.card_index import definitions, registration_sites  # noqa: E402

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

# 模板的中文读法（照引擎里同形状单卡文件的口径），进 /// <summary>。
READINGS = {
    "battlecry-deal-damage": "「一个敌人」是敌方的英雄和随从里随机挑一个（RandomTask 取 __POOL__），再对它打 __N__ 点伤害；没有候选时 RandomTask 返回 STOP，链到这里为止。",
    "deathrattle-deal-damage": "「一个敌人」是敌方的英雄和随从里随机挑一个（RandomTask 取 __POOL__），再对它打 __N__ 点伤害；没有候选时 RandomTask 返回 STOP，链到这里为止。亡语在随从移出战场之后结算。",
    "battlecry-summon-n": "召唤物经 SummonTask 落场；场满时 SummonTask 返回 STOP，包一层条件，不挡后面的任务。",
    "deathrattle-summon": "亡语在随从移出战场之后结算，满场时它腾出的位置正好给召唤物（SummonSide.DEATHRATTLE）；本体还在场上时被触发而场已满，就不召唤。",
    "battlecry-draw-n": "抽 N 张牌走 DrawTask，没有别的分叉。",
    "battlecry-buff": "+A/+H 经附魔 __ENCHANT__ 发给你的随从（EntityType.MINIONS），沉默可去。",
    "spell-deal-damage": "需目标（REQ_TARGET_TO_PLAY），对目标打 __N__ 点伤害；$N 吃法强，#N 不吃。",
    "minion-keywords": "关键词在定义标签里，本体没有行为。",
}

READINGS_EN = {
    "battlecry-deal-damage": "battlecry deals N damage to a random enemy",
    "deathrattle-deal-damage": "deathrattle deals N damage to a random enemy",
    "battlecry-summon-n": "battlecry summons N of the token",
    "deathrattle-summon": "deathrattle summons N of the token where the minion died",
    "battlecry-draw-n": "battlecry draws N cards",
    "battlecry-buff": "battlecry gives your minions +A/+H through the enchant",
    "spell-deal-damage": "the spell deals N damage to the target",
    "minion-keywords": "the minion carries only its keyword tags",
}


# ---------------------------------------------------------------- spec 解析

def parse_params(raw: str) -> dict:
    """`a=1;b=2` → dict；空串 → {}。"""
    out = {}
    for item in (raw or "").split(";"):
        item = item.strip()
        if not item:
            continue
        key, _, value = item.partition("=")
        out[key.strip()] = value.strip()
    return out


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
        if not re.fullmatch(r"[A-Za-z0-9_]+", cid):
            raise ValueError(f"{path}:{lineno}: bad card id {cid!r}")
        if not dbf.isdigit():
            raise ValueError(f"{path}:{lineno}: dbfId must be a number, got {dbf!r}")
        rows.append({"id": cid, "dbf": int(dbf), "fp": fp, "template": template, "params": parse_params(params)})
    return rows


# ---------------------------------------------------------------- 文本参数抽取（best-effort）

def clean_text(text: str) -> str:
    """卡面文字去标签、并折行，供抽取与注释使用。"""
    return re.sub(r"\s+", " ", (text or "").replace("[x]", "").replace("<b>", "").replace("</b>", "")
                  .replace("<i>", "").replace("</i>", "").replace("\n", " ")).strip()


def extract_text_params(text: str, template: str) -> dict:
    """从英文卡面文字抽模板参数。BEST-EFFORT：只认最直白句式，抽不出返回 {}，绝不猜。"""
    text = clean_text(text)
    out = {}
    if template in ("battlecry-deal-damage", "deathrattle-deal-damage"):
        m = re.search(r"[Dd]eal \$(\d+) damage to a random enemy( minion)?", text) \
            or re.search(r"[Dd]eal (\d+) damage to a random enemy( minion)?", text)
        if m:
            out["damage"] = m.group(1)
            out["pool"] = "enemy_minion" if m.group(2) else "enemy"
    elif template == "battlecry-draw-n":
        m = re.search(r"[Dd]raw (\d+) cards?\.", text)
        if m:
            out["count"] = m.group(1)
    elif template == "battlecry-buff":
        m = re.search(r"[Gg]ive your (?:other )?minions \+(\d+)/\+(\d+)", text)
        if m:
            out["attack"], out["health"] = m.group(1), m.group(2)
    elif template in ("battlecry-summon-n", "deathrattle-summon"):
        m = re.search(r"[Ss]ummon (a|an|one|two|three|four|five|\d+)", text)
        if m:
            word = m.group(1)
            out["count"] = str(NUM_WORDS.get(word, word))
    elif template == "spell-deal-damage":
        m = re.fullmatch(r"[Dd]eal \$?(\d+) damage( to a minion)?\.?", text)
        if m:
            out["damage"] = m.group(1)
            out["target"] = "minion" if m.group(2) else "any"
    elif template == "minion-keywords":
        found = [KEYWORD_TAGS[k].lower() for k in KEYWORD_TAGS
                 if re.search(rf"\b{k}(?![A-Za-z])", text, re.IGNORECASE)]
        if found:
            out["keywords"] = ",".join(found)
    return out


def fill_params(row: dict, en_text: str) -> tuple:
    """缺的参数先 best-effort 抽取 → (参数 dict, 抽取来源说明列表)。"""
    params = dict(row["params"])
    notes = []
    need = REQUIRED_PARAMS.get(row["template"], ())
    if any(key not in params for key in need):
        extracted = extract_text_params(en_text, row["template"])
        for key, value in extracted.items():
            if key not in params:
                params[key] = value
                notes.append(f"{key}={value} (best-effort from card text)")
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
    missing = [k for k in REQUIRED_PARAMS.get(template, ()) if k not in params]
    if missing:
        return f"missing params {missing} (not extractable from card text)"
    if template in ("battlecry-deal-damage", "deathrattle-deal-damage") and params.get("pool", "enemy") not in ("enemy", "enemy_minion"):
        return f"unsupported pool {params.get('pool')!r}"
    if template == "spell-deal-damage":
        if params.get("target") not in ("any", "minion"):
            return f"unsupported target {params.get('target')!r} (fixed-hero damage needs a human call)"
        if params.get("spell_damage", "0") not in ("0", "1"):
            return f"unsupported spell_damage {params.get('spell_damage')!r}"
    if template == "minion-keywords":
        keys = [k.strip() for k in params["keywords"].split(",") if k.strip()]
        bad = [k for k in keys if k not in KEYWORD_TAGS]
        if bad or not keys:
            return f"unknown keywords {bad}"
    for key in ("token_dbf", "enchant_dbf"):
        if key in params and not params[key].isdigit():
            return f"{key} must be a number"
    return None


def render_body(template: str, params: dict) -> tuple:
    """渲染 Configure 里的行为体与同文件的 token/附魔 [LeagueCard] 段 → (体, 额外段列表, None) 或 (None, None, 跳过原因)。"""
    slot = TASK_SLOT.get(template)
    pad = " " * 12
    if template == "minion-keywords":
        kws = ", ".join(KEYWORD_TAGS[k.strip()] for k in params["keywords"].split(","))
        return f"{pad}// 关键词（{kws}）在定义标签里，本体只点亮 Implemented。", [], None
    if template in ("battlecry-deal-damage", "deathrattle-deal-damage"):
        pool = "EntityType.OP_MINIONS" if params.get("pool") == "enemy_minion" else "EntityType.ENEMIES"
        tree = TREE_DEAL_RANDOM.replace("__POOL__", pool).replace("__N__", params["damage"])
        body = f"{pad}card.Power = new Power {{\n{pad}    {slot} = {tree}\n{pad}}};"
        return body, [], None
    if template in ("battlecry-summon-n", "deathrattle-summon"):
        side = "SummonSide.DEATHRATTLE" if template == "deathrattle-summon" else "SummonSide.DEFAULT"
        tree = TREE_SUMMON.replace("__TOKEN__", params["token"]).replace("__N__", params["count"]).replace("__SIDE__", side)
        tfp = "" if params.get("token_fp", "-") == "-" else params["token_fp"]
        tattr = f'[LeagueCard("{params["token"]}", {params["token_dbf"]}, Version = "{tfp}")]' if tfp \
            else f'[LeagueCard("{params["token"]}", {params["token_dbf"]})]'
        extra = [(
            f"\n\n        {tattr}\n"
            f"        internal static void ConfigureToken(Card card)\n"
            f"        {{\n"
            f"            card.Implemented = true;\n"
            f"            // TODO(需人工): verify the token's definition row covers its stats and tags.\n"
            f"        }}"
        )]
        body = f"{pad}card.Power = new Power {{\n{pad}    {slot} = {tree}\n{pad}}};"
        return body, extra, None
    if template == "battlecry-draw-n":
        body = f"{pad}card.Power = new Power {{ {slot} = new DrawTask({params['count']}) }};"
        return body, [], None
    if template == "battlecry-buff":
        fp = params.get("enchant_fp", "-")
        version = f', Version = "{fp}"' if fp != "-" else ""
        extra = [(
            f"\n\n        [LeagueCard(\"{params['enchant']}\", {params['enchant_dbf']}{version})]\n"
            f"        internal static void ConfigureEnchant(Card card)\n"
            f"        {{\n"
            f"            card.Implemented = true;\n"
            f"            card.Power = new Power {{ Enchant = new Enchant(Effects.Attack_N({params['attack']}), Effects.Health_N({params['health']})) }};\n"
            f"        }}"
        )]
        body = f"{pad}card.Power = new Power {{ {slot} = new AddEnchantmentTask(\"{params['enchant']}\", EntityType.MINIONS) }};"
        return body, extra, None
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


def render_engine_card(row: dict, facts: dict) -> tuple:
    """渲染引擎卡文件全文 → (全文, 抽取说明列表) 或 (None, 跳过原因)。"""
    template = row["template"]
    if template not in TEMPLATES:
        return None, f"unknown template {template!r}"
    cid, dbf, fp = row["id"], row["dbf"], row["fp"]
    wild_row = facts.get("wild", {}).get(cid)
    in_base = cid in facts.get("base", {})
    if wild_row and not wild_row.get("fp"):
        return None, "wild row has no fp (league-versions would flag it)"
    if not wild_row and not in_base:
        # skeleton.py 同一口径：先进池（tokens.txt / meta），生成器不猜定义行。
        return None, "no definition row in wild.json or the engine base card file (pool it first)"
    definition = wild_row or facts["base"][cid]
    actual = definition.get("dbf") or definition.get("dbfId")
    if not actual or (dbf and dbf != actual):
        return None, f"dbfId mismatch: spec={dbf}, definition={actual}"
    if fp and fp != definition.get("fp"):
        return None, f"fp mismatch: spec={fp}, definition={definition.get('fp')}"
    dbf, fp = actual, definition.get("fp")

    params, notes = fill_params(row, ((facts.get("en", {}).get(cid) or {}).get("text") or ""))
    if template == "minion-keywords" and params.get("keywords") == "none":
        source = facts.get("en", {}).get(cid) or {}
        if source.get("text") or source.get("mechanics") or source.get("type") != "MINION":
            return None, "a vanilla minion must have no card text or mechanics"
        body, extra, fail2 = "", [], None
    else:
        fail = check_params(template, params)
        if fail:
            return None, fail
        body, extra, fail2 = render_body(template, params)
    if fail2:
        return None, fail2

    usings = "\n".join(f"using {ns};" for ns in USINGS[template])
    attr = f'[LeagueCard("{cid}", {dbf}, Version = "{fp}")]' if fp else f'[LeagueCard("{cid}", {dbf})]'
    name = (facts.get("en", {}).get(cid) or {}).get("name") or cid
    text = clean_text((facts.get("zh", {}).get(cid) or {}).get("text") or (facts.get("en", {}).get(cid) or {}).get("text") or "")
    ctype = ((facts.get("zh", {}).get(cid) or {}).get("type") or (facts.get("en", {}).get(cid) or {}).get("type") or "?").lower()
    reading = READINGS.get(template, "")
    reading = reading.replace("__N__", params.get("damage", params.get("count", "N")))
    reading = reading.replace("__POOL__", "EntityType.OP_MINIONS" if params.get("pool") == "enemy_minion" else "EntityType.ENEMIES")
    reading = reading.replace("__ENCHANT__", params.get("enchant", "<id>e"))
    source = "wild.json 行" if wild_row else "引擎基础卡文件行"
    head = (
        f"{usings}\n\n"
        f"namespace {NAMESPACE}\n"
        "{\n"
        f"    /// <summary>\n"
        f"    /// {name}（{cid}，dbf {dbf}）：{ctype}，定义行来自{source}。卡面文本「{text}」。\n"
        f"    /// {reading}\n"
        f"    /// 规则出处（Hearthstone Wiki 的 {name} 页）：TODO(需人工) 补引 Notes/Rulings 原句；页面没有裁定的写「按卡面文本实现」。\n"
        f"    /// </summary>\n"
        f"    internal static class {class_name(cid)}\n"
        "    {\n"
        f"        {attr}\n"
        "        internal static void Configure(Card card)\n"
        "        {\n"
        "            card.Implemented = true;\n"
        f"{body}\n"
        "        }"
        + "".join(extra)
        + "\n    }\n}\n"
    )
    if template == "minion-keywords":
        title = (facts.get("zh", {}).get(cid) or {}).get("name") or name
        head = (f"// {title}（{cid}）由 LeagueCard 登记，随从属性取自卡表。\n"
                + head[:head.index("    ///")] + head[head.index("    internal static class"):])
    return head, notes


# ---------------------------------------------------------------- proof

def render_proof(row: dict, facts: dict) -> str:
    """渲染 proof 骨架：机械可推导的断言写死，其余 // TODO(需人工)。"""
    cid = row["id"]
    template = row["template"]
    en_text = (facts.get("en", {}).get(cid) or {}).get("text") or ""
    params, _ = fill_params(row, en_text)
    name = (facts.get("en", {}).get(cid) or {}).get("name") or cid
    tags = list(TEMPLATE_TAGS.get(template, [])) + [KEYWORD_TAGS[k.strip()] for k in params.get("keywords", "").split(",") if k.strip() in KEYWORD_TAGS]
    registered = [cid] + [params[key] for key in ("token", "enchant") if params.get(key)]
    reg_line = ", ".join(f'"{x}"' for x in registered)
    numbers = render_numbers(cid, name, ctype_of(facts, cid), tags, facts)
    if template == "minion-keywords" and "TODO" not in numbers:
        checks = " && ".join(["body.Card.Id == Id", "body.AttackDamage == body.Card[GameTag.ATK]",
                             "body.Health == body.Card[GameTag.HEALTH]"] + [f"body[GameTag.{tag}] == 1" for tag in tags])
        return (f"// {cid} 的定义与实际进场属性。\nusing SabberStoneCore.Enums;\nusing SabberStoneCore.Model;\n\n"
                f"internal static class {class_name(cid)}Proof\n{{\n"
                f'    private const string Id = "{cid}";\n\n    [GroupProof("card-{cid}")]\n'
                "    internal static void Run()\n    {\n        MechanicProof.Registered(Id);\n        Numbers();\n"
                "        var game = MechanicProof.NewGame();\n        var p = game.Player1;\n"
                "        MechanicProof.SetHand(p, Id);\n        MechanicProof.Mana(p, 10);\n"
                "        MechanicProof.Play(p, MechanicProof.InHand(p, Id));\n        var body = p.BoardZone[0];\n"
                f'        Check({checks}, "minion in play");\n    }}\n{numbers}\n'
                "    private static void Check(bool ok, string message) => MechanicProof.Check(ok, message);\n}\n")
    return (
        "using SabberStoneCore.Enums;\n"
        "using SabberStoneCore.Model;\n"
        "using SabberStoneCore.Model.Entities;\n"
        "\n"
        f"// {name}（{cid}，引擎文件 Sets/League/{cid}.cs）的逐卡证明骨架：机械可推导的断言已写死，\n"
        "// 场景断言留 TODO(需人工)；检查信息用英文（有些 Windows 终端会把中文显示成乱码）。\n"
        f"internal static class {class_name(cid)}Proof\n"
        "{\n"
        f"    private const string Id = \"{cid}\";\n"
        "\n"
        f"    [GroupProof(\"card-{cid}\")]\n"
        "    internal static void Run()\n"
        "    {\n"
        f"        MechanicProof.Registered({reg_line});\n"
        "        Numbers();\n"
        f"        // TODO(需人工): one scenario per ability, named after the behaviour, asserting the settled\n"
        f"        // result ({READINGS_EN.get(template, template)}). A smoke game is not a regression test.\n"
        "        Smoke();\n"
        "    }\n"
        f"{numbers}\n"
        "    private static void Smoke()\n"
        "    {\n"
        "        // TODO(需人工): one full game line playing this card at least once, asserting a visible result.\n"
        "    }\n"
        "\n"
        "    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);\n"
        "}\n"
    )


def ctype_of(facts: dict, cid: str) -> str:
    row = facts.get("zh", {}).get(cid) or facts.get("en", {}).get(cid) or {}
    return (row.get("type") or "").upper()


def render_numbers(cid: str, name: str, ctype: str, tags: list, facts: dict) -> str:
    """Numbers()：facts 数值齐全就写死断言；缺任何一项整体留 TODO(需人工)，不写半截断言。"""
    wild_row = facts.get("wild", {}).get(cid) or facts.get("base", {}).get(cid) or {}
    zh_row = facts.get("zh", {}).get(cid) or {}
    en_row = facts.get("en", {}).get(cid) or {}
    tags_dict = dict(wild_row.get("tags") or {})
    cost, atk, health = tags_dict.get(48), tags_dict.get(47), tags_dict.get(45)
    card_class = (zh_row.get("cardClass") or en_row.get("cardClass") or "").upper()
    rarity = (zh_row.get("rarity") or en_row.get("rarity") or "").upper()
    collectible = bool(en_row.get("collectible")) or bool(zh_row.get("collectible"))
    if not (ctype and card_class and rarity and cost is not None):
        return (
            "    // TODO(需人工): Numbers() — facts 数值不全（type/class/rarity/cost），补齐后\n"
            "    private static void Numbers() => Check(false, \"missing card facts\");"
        )
    parts = [f"card.Type == CardType.{ctype}"]
    if ctype == "MINION" and atk is not None and health is not None:
        parts.append(f"card[GameTag.ATK] == {atk} && card[GameTag.HEALTH] == {health}")
    if collectible:
        parts.append("card.Collectible")
    parts.append(f"card.Cost == {cost}")
    parts.append(f"card.Class == CardClass.{card_class}")
    parts.append(f"card.Rarity == Rarity.{rarity}")
    parts += [f"card[GameTag.{t}] == 1" for t in tags]
    joined = " && ".join(parts)
    stat = f"{cost} mana {atk}/{health}" if ctype == "MINION" and atk is not None else f"{cost} mana"
    tail = ", {card[GameTag.ATK]}/{card[GameTag.HEALTH]}" if ctype == "MINION" and atk is not None else ""
    message = '$"' + cs_string(name) + f' is a {stat} {card_class.lower()} {rarity.lower()} {{card.Cost}}-cost card{tail}"'
    # 运行时展示嵌入定义行的英文，基础卡可能仍使用关键词改名前的完整描述。
    text = clean_text(wild_row.get("text") or en_row.get("text") or "")[:60]
    text_check = ""
    if text:
        text_check = (
            "\n        string text = System.Text.RegularExpressions.Regex.Replace(\n"
            "            card.Text.Replace(\"[x]\", \"\").Replace(\"<b>\", \"\").Replace(\"</b>\", \"\"), @\"\\s+\", \" \");\n"
            f"        Check(text.Contains(\"{cs_string(text)}\"), $\"its text: {{text}}\");"
        )
    body = (
        "\n    // 卡表行（facts）的真实数值——生成器预填，不许手抄。\n"
        "    private static void Numbers()\n"
        "    {\n"
        "        var card = Cards.FromId(Id);\n"
        f"        Check({joined},\n"
        f"            {message});{text_check}\n"
        "    }"
    )
    return body


# ---------------------------------------------------------------- CLI

def resolve_auxiliary(row: dict, facts: dict) -> bool:
    """主卡和随附登记共用定义索引，拒绝按过期 spec 写入另一张卡的身份。"""
    params = row["params"]
    for kind in ("token", "enchant"):
        if kind not in params:
            continue
        cid = params[kind]
        definition = facts["wild"].get(cid) or facts["base"].get(cid)
        if not definition or not definition.get("dbf") or (cid in facts["wild"] and not definition.get("fp")):
            return False
        dbf, fp = str(definition["dbf"]), definition.get("fp", "-")
        if params.get(kind + "_dbf", "0") not in ("0", dbf) or params.get(kind + "_fp", fp) != fp:
            return False
        params.update({kind + "_dbf": dbf, kind + "_fp": fp})
    return True


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="spec 驱动的 League 卡文件 + proof 骨架生成器")
    parser.add_argument("--spec", required=True, help="spec TSV 路径")
    parser.add_argument("--out-root", required=True, help="仓库根（必须显式给，缺省拒绝写）")
    parser.add_argument("--only", action="append", default=[], help="只处理这些卡 ID（可重复）")
    args = parser.parse_args(argv)

    out_root = Path(args.out_root).resolve()
    if not (out_root / "engine").is_dir() or not (out_root / "tests").is_dir():
        print(f"refusing to write: {out_root} does not look like the repo root (no engine/ or tests/)")
        return 2

    rows = parse_spec(Path(args.spec))
    if args.only:
        wanted = set(args.only)
        rows = [r for r in rows if r["id"] in wanted]
    facts = load_facts(out_root)
    sites = registration_sites((out_root / ENGINE_DIR).parents[2])
    written, skipped = 0, 0
    for row in rows:
        cid = row["id"]
        engine_path = out_root / ENGINE_DIR / f"{cid}.cs"
        proof_path = out_root / PROOF_DIR / f"{cid}.cs"
        if engine_path.exists() or proof_path.exists():
            which = "engine file" if engine_path.exists() else "proof"
            print(f"skip {cid}: {which} already exists (idempotent, not overwritten)")
            skipped += 1
            continue
        declared = [cid] + [row["params"][key] for key in ("token", "enchant") if key in row["params"]]
        conflict = next((key for key in declared if key in sites), None)
        if conflict or len(set(declared)) != len(declared):
            print(f"skip {cid}: duplicate registration {conflict or cid} {sites.get(conflict, [])}")
            skipped += 1
            continue
        if not resolve_auxiliary(row, facts):
            print(f"skip {cid}: missing or conflicting token/enchantment definition")
            skipped += 1
            continue
        engine_text, note = render_engine_card(row, facts)
        if engine_text is None:
            print(f"skip {cid}: {note}")
            skipped += 1
            continue
        for item in (note if isinstance(note, list) else [note]):
            print(f"{cid}: param {item}")
        proof_text = render_proof(row, facts)
        engine_path.parent.mkdir(parents=True, exist_ok=True)
        proof_path.parent.mkdir(parents=True, exist_ok=True)
        engine_path.write_text(engine_text, encoding="utf-8", newline="\n")
        proof_path.write_text(proof_text, encoding="utf-8", newline="\n")
        for key in declared:
            sites[key] = [engine_path.name]
        written += 1
        print(f"{cid}: engine -> {engine_path.relative_to(out_root)}, proof -> {proof_path.relative_to(out_root)}")
    print(f"done: written={written} skipped={skipped} (every skip above carries its reason)")
    return 0


if __name__ == "__main__":
    # 捕获/管道下的 stdout 没有 reconfigure（unittest、pytest capture），有才调。
    reconf = getattr(sys.stdout, "reconfigure", None)
    if reconf is not None:
        reconf(encoding="utf-8")
    sys.exit(main())
