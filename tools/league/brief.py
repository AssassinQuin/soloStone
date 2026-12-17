"""卡牌单元的开工简报: 一条命令给出写一张联赛卡要先查的东西。

用法:
    python -I -B tools/league/brief.py <ID> [ID...]          打印每张卡的简报
    python -I -B tools/league/brief.py --skeleton <ID> ...   按 [LeagueCard] 标准形式落两个骨架文件

简报内容: 卡表数值和中英文文本、定义行的 fp、登记状态(引擎里 / origin/main 上被占用)、
文本最接近的三张已实现卡、机制挂钩的入口提示、wiki 页地址。
骨架只落卡文件和 proof 的壳: 数值断言按卡表预填, 行为留 TODO; 页源核对仍是人工一步。

只读本仓库的 facts/ 与引擎源码, 可选地跑一次 git grep 查 origin/main; 不联网。
"""

import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
LEAGUE = ROOT / "engine/SabberStoneCore/src/CardSets/Client/Sets/League"
SETS = ROOT / "engine/SabberStoneCore/src/CardSets/Client/Sets"
PROOFS = ROOT / "tests/league/Cards"

# 文本关键词 -> 引擎入口。出处见 tracker 2.2 与 AGENTS.md 的 Cards 一节; 只列查得到的。
# 定义行 tags 的常见号码读成名字 (tracker 2.1: HEALTH 45, ATK 47, COST 48; 编号不是位置)。
TAG_NAMES = {45: "HEALTH", 47: "ATK", 48: "COST", 49: "ATK/HEALTH?", 194: "DURABILITY", 200: "RACE", 202: "CARDTYPE",
             203: "RARITY", 199: "SET", 114: "COLLECTIBLE?", 217: "DEATHRATTLE?", 251: "SECRET", 279: "TAUNT",
             291: "DIVINE_SHIELD", 302: "WINDFURY?", 335: "DEATHRATTLE"}


def decode_tags(row):
    out = []
    for tag, value in (row.get("tags") or [])[:14]:
        name = TAG_NAMES.get(tag, f"tag{tag}")
        out.append(f"{name}={value}")
    return " ".join(out)


HOOKS = [
    (r"战吼", "战吼 = Power.PowerTask (CustomTask/PowerTask); 选择型走 DecisionBattlecry/LeagueChoices (见 2.2)"),
    (r"亡语", "亡语 = Power.DeathrattleTask; 召唤用 SummonSide.DEATHRATTLE + 满场判断 (AGENTS.md 坑)"),
    (r"发现", "发现 = DiscoverRules (固定配方传 PrepareDiscover, 选择 LeagueChoices.DiscoverPick)"),
    (r"抉择", "抉择 = card.ChooseOne + ChooseOneOptions, 按文本顺序 (choose-one-options)"),
    (r"光环|你的其他", "光环 = Aura (AuraType/HANDS/BOARD), 效果用 typed Effect (坑: 不写裸 Effect)"),
    (r"法术迸发", "SpellburstRules.Trigger(task) (Actions/SpellburstRules.cs)"),
    (r"锻造", "card.ForgeTarget (Actions/HandActionRules)"),
    (r"腐蚀", "HandProgressMode.HigherCostPlayed (Actions/HandActionRules)"),
    (r"灌注", "ImbueRules (Actions/ImbueRules.cs, 2026-12-15 后已有)"),
    (r"吸血", "LIFESTEAL 标签/Effects; 结算在 TakeDamage"),
    (r"冻结", "FREEZE 标签/FreezeTask"),
    (r"潜行", "STEALTH 标签 (攻击后由引擎解除)"),
    (r"嘲讽", "TAUNT 标签"),
    (r"冲锋|突袭", "CHARGE/RUSH 标签; 突袭的当回合可攻击由引擎处理"),
    (r"圣盾", "DIVINE_SHIELD 标签"),
    (r"风怒", "WINDFURY 标签"),
    (r"亡语.*召唤|召唤一个", "SummonSide.DEATHRATTLE; 满场用 BoardZone.IsFull 判断 (AGENTS.md 坑)"),
    (r"洗入你的牌库|洗牌", "ShuffleIntoDeck 类任务; 随机池见 AGENTS.md 离线池条目"),
    (r"抽一张|抽两张|抽.*张", "Generic.DrawFromDeck / DrawTask; 满手烧牌要证明 (坑)"),
    (r"随机", "随机池: 固定池 game.Random + OnRandomHappened, 发现池只收已实现卡"),
    (r"你使用过|本局对战中", "对局历史 = HistoryFacts.Query.Plays (GDB_131 先例)"),
    (r"每当本随从攻击", "AfterAttackRules.Register (Actions/AfterAttackRules.cs)"),
    (r"英雄技能", "英雄技能 = HERO_POWER 行; Refresh 用 HeroPowerRefreshRules"),
    (r"奥秘", "奥秘 = Secret zone; 计数按 CounterRules"),
    (r"任务", "任务 = QuestDefinition; 任务线的下一段走 QuestRules.InstallNextStep"),
    (r"武器", "武器 = weapon 行 (Attack/Weapon 规则); 耐久 DURABILITY"),
    (r"法术伤害|法强", "SPELL_DAMAGE 标签; $数字是英雄技能伤害不是法强"),
    (r"在本回合|直到.*回合|下个回合", "一次性效果 = TAG_ONE_TURN_EFFECT (坑: 覆盖所有来源)"),
    (r"变形|变成", "变形按当前费用, TransformTask/ChangeEntity (坑: 不用印的費用)"),
    (r"费.*降低|费用减", "减费 = enchant + EffectOperator.ADD on COST; 下限钳在 CostRules.AtLeast"),
    (r"地标", "地标 = LANDMARK 行 (E10 后引擎有地标); 控制地标数问 BoardZone/Landmark"),
    (r"快枪", "Quickdraw 判定在 Actions/KeywordRules.cs, 目标跟 KeywordRules.QuickdrawReplacesTarget"),
    (r"磁力", "磁力 = MagneticTask (合并附魔 <id>e, 表里叫 e1 时有 fallback)"),
    (r"星舰|星舰组件", "星舰 = StarshipRules.IsPiece + LaunchStarshipTask (5 费, PlayerTaskType.LAUNCH_STARSHIP)"),
    (r"泰坦", "泰坦 = card.TitanAbilities + TitanTask; 技能牌是 0 费法术 [LeagueCard], 不发施法事件"),
    (r"弃掉|弃牌", "弃牌 = TriggerType.DISCARD (HAND/SELF, FurnaceFuel 同写法); 弃牌 API 是 Generic.DiscardBlock"),
    (r"没有相同的牌|没有重复", "无重复牌库判定 = 组牌规则的现成检查 (雷纳索尔/雷诺一族, E11 先例)"),
    (r"梦境", "梦境牌 = 伊瑟拉的五行衍生物; 已实现卡 CS3_033 的配置是现成参照"),
    (r"装备一把", "装备武器 = WeaponTask/首席随从的现成装备任务"),
    (r"火焰法术|奥术法术|法术派系", "派系池 = OfflinePoolFilter(spellSchool=N), 圣光派系 HolySpell 是先例"),
    (r"复制你的手牌|复制", "复制进手 = Entity.FromCard + Generic.AddHandPhase (满手烧牌要证明)"),
    (r"牌库顶", "置顶牌库 = Generic.ShuffleIntoDeck/DeckZone 顶部操作, 底/顶要分清"),
    (r"旅.*路线|选择一条", "选择型战吼 = DecisionBattlecry/LeagueChoices; 选项牌是衍生 [LeagueCard]"),
    (r"法力渴求", "Manathirst 判定在 Actions/KeywordRules.cs, 目标跟 KeywordRules.ManathirstTarget"),
    (r"每当你施放.*法术后|在你施放", "施法后触发 = TriggerType.AFTER_PLAY_CARD (只在手里施放的法术, 零售规则)"),
]

ZH_CLASS = {"MAGE": "法师", "WARLOCK": "术士", "DRUID": "德鲁伊", "HUNTER": "猎人", "PALADIN": "圣骑士",
            "PRIEST": "牧师", "ROGUE": "盗贼", "SHAMAN": "萨满", "WARRIOR": "战士",
            "DEATHKNIGHT": "死亡骑士", "DEMONHUNTER": "恶魔猎手", "NEUTRAL": "中立"}


def load_json(path):
    return json.loads(path.read_text(encoding="utf-8"))


def load_tables():
    zh = {c["id"]: c for c in load_json(ROOT / "facts/league/source/cards.zh.json")}
    en = {c["id"]: c for c in load_json(ROOT / "facts/league/source/cards.en.json")}
    return zh, en


def load_rows():
    """wild.json: 首行是头, 之后每行一行定义。返回 id -> 行。"""
    rows = {}
    for line in (ROOT / "facts/league/wild.json").read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if line.startswith('{"id"'):
            try:
                row = json.loads(line.rstrip(",] \t"))
            except json.JSONDecodeError:
                continue
            rows[row["id"]] = row
    return rows


def load_tokens():
    text = (ROOT / "facts/league/tokens.txt").read_text(encoding="utf-8")
    return {l.strip() for l in text.splitlines() if l.strip() and not l.strip().startswith("#")}


def scan_registry():
    """引擎 Client/Sets 里登记过的 id -> 相对路径。"""
    found = {}
    pattern = re.compile(r'"([A-Z][A-Z0-9]{1,9}_[0-9A-Za-z]*)"')
    for path in SETS.rglob("*.cs"):
        rel = path.relative_to(ROOT).as_posix()
        for m in pattern.finditer(path.read_text(encoding="utf-8", errors="ignore")):
            found.setdefault(m.group(1), rel)
    return found


def taken_on_origin(card_id):
    """origin/main 上登记过这张卡没有 (一卡一主)。连不上 git/网就返回 None。"""
    try:
        r = subprocess.run(["git", "grep", "-q", "-F", f'"{card_id}"', "origin/main", "--",
                            "engine/SabberStoneCore/src/CardSets/Client/Sets"],
                           cwd=ROOT, capture_output=True)
        return r.returncode == 0
    except OSError:
        return None


def bigrams(text):
    text = re.sub(r"<[^>]+>|\[[x×]\]|\s|[，。：、「」（）()！？,.:;!?\"']", "", text)
    return {text[i:i + 2] for i in range(len(text) - 1)} if len(text) > 1 else {text}


def neighbours(card_id, zh_text, implemented, rows, table):
    mine = bigrams(zh_text or "")
    if not mine:
        return []
    scored = []
    for other in implemented:
        if other == card_id:
            continue
        text = rows.get(other, {}).get("text") or (table.get(other) or {}).get("text") or ""
        if not text.strip():
            continue
        bag = bigrams(text)
        union = mine | bag
        score = len(mine & bag) / len(union) if union else 0.0
        if score > 0:
            scored.append((score, other))
    scored.sort(reverse=True)
    return scored[:3]


def class_name(card_id, table):
    en = table.get(card_id, {}).get("name") or card_id
    words = re.findall(r"[A-Za-z0-9']+", en)
    camel = "".join(w[:1].upper() + w[1:].replace("'", "") for w in words)
    return re.sub(r"[^A-Za-z0-9]", "", camel) or "Unknown"


def slug(en_name):
    words = re.findall(r"[A-Za-z0-9']+", en_name or "")
    return "-".join(w.lower().replace("'", "") for w in words) or "unknown"


def clean(text):
    return re.sub(r"\s+", " ", re.sub(r"<[^>]+>|\[[x×]\]", "", text or "(无)")).replace("\xa0", " ").strip()


def brief_one(card_id, zh, en, rows, tokens, registry):
    z = zh.get(card_id)
    e = en.get(card_id)
    row = rows.get(card_id)
    out = [f"== {card_id} =="]
    if not z:
        out.append("  卡表里没有这一行: 先 python tools/league/carddb.py update 刷新, 或核对 ID。")
        return "\n".join(out)
    cls = ZH_CLASS.get(z.get("cardClass"), z.get("cardClass"))
    stats = ""
    if z.get("type") == "MINION":
        stats = f"{z.get('cost')} 费 {z.get('attack')}/{z.get('health')}"
        if z.get("race"):
            stats += f" {z['race']}"
    elif z.get("type") == "WEAPON":
        stats = f"{z.get('cost')} 费 {z.get('attack')}/{z.get('durability')} 武器"
    else:
        stats = f"{z.get('cost')} 费 {z.get('type', '').lower()}"
    out.append(f"  {z.get('name')}（{card_id}，dbf {z.get('dbfId')}）{cls} {stats}")
    out.append(f"  英文名: {e.get('name') if e else '?'}   页: https://hearthstone.wiki.gg/wiki/{(e.get('name') if e else card_id).replace(' ', '_')}")
    out.append(f"  中文文本: {clean(z.get('text'))}")
    out.append(f"  英文文本: {clean(e.get('text')) if e else '(无)'}")
    if row:
        out.append(f"  定义行: wild.json 有 (fp {row['fp']}, dbf {row['dbf']}; {decode_tags(row)})")
    elif card_id in tokens:
        out.append("  定义行: 在 tokens.txt 里但 wild.json 没有行 -> 跑 tools/gen_league_facts.py 重新生成")
    else:
        out.append("  定义行: 没有 -> 下一步: ① ID 进 facts/league/tokens.txt ② python -I -B tools/gen_league_facts.py"
                   " ③ 取新行的 fp ④ --skeleton 落骨架 ⑤ 下载卡页核对规则 (补丁记录读到最后一行)")
    reg = registry.get(card_id)
    out.append(f"  引擎登记: {reg or '没有 (空缺, 本单元的工作对象)'}")
    if reg:
        out.append("  注意: 树里已有登记 -> 先查 origin/main 是谁占的, 不要重复登记")
    near = neighbours(card_id, z.get('text') or "", set(registry), rows, zh)
    out.append("  近邻卡: " + (", ".join(f"{i} ({s:.2f}, {registry.get(i, '?')})" for s, i in near) or "(没有够近的)"))
    text = (z.get("text") or "") + " " + (e.get("text") or "")
    hits = [hint for pat, hint in HOOKS if re.search(pat, text)]
    out.append("  挂钩提示:")
    for hint in hits[:6]:
        out.append(f"    - {hint}")
    if not hits:
        out.append("    - (没命中关键词表 -> 查 tracker 2.2)")
    return "\n".join(out)


CARD_TEMPLATE = """using System;
using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{{
    /// <summary>
    /// {zh_name}（{id}，dbf {dbf}）：{stats_line}，卡表文本「{zh_text}」。
    /// 规则出处（Hearthstone Wiki 的 {en_name} 页，日期，下载原页读过）：TODO 填页面给出的规则与 Notes。
    /// </summary>
    internal static class {cls_name}
    {{
        internal const int DbfId = {dbf};

        [LeagueCard("{id}", DbfId, Version = "{fp}")]
        internal static void Configure(Card card)
        {{
            card.Implemented = true;
            // TODO: 按 <en_name> 页写 Power / Trigger；出处写在上面的 summary。
        }}
    }}
}}
"""

PROOF_TEMPLATE = """using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// {zh_name}（{id}，引擎文件 Sets/League/{id}.cs）：{stats_line}，「{zh_text}」
// 断言：卡表数值、TODO 每条行为一条断言、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class {id}Proof
{{
    private const string Id = "{id}";

    [GroupProof("card-{id}")]
    internal static void Run()
    {{
        MechanicProof.Registered(Id);
        Numbers();
        Smoke();
    }}

    private static void Numbers()
    {{
        var card = Cards.FromId(Id);
        MechanicProof.Check(card.Cost == {cost}, $"cost: {{card.Cost}}");
{stat_asserts}    }}

    private static void Smoke()
    {{
        var run = MechanicProof.Smoke("{slug}", new[] {{ Id }}.Concat(MechanicProof.Classics).ToArray());
        MechanicProof.Check(run.Played.GetValueOrDefault(Id) > 0, "{en_name} was played in the smoke games");
        Console.WriteLine("  {en_name} was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }}

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}}
"""


def skeleton(card_id, zh, en, rows):
    z = zh.get(card_id)
    row = rows.get(card_id)
    if not z or not row:
        print(f"  {card_id}: 没有卡表行或定义行, 先补 tokens.txt 并重新生成 facts, 再 --skeleton")
        return
    if "Version" not in (row.get("fp") or ""):
        pass  # fp 是普通字符串, 这一行只为可读性
    e = en.get(card_id) or {}
    stats_line = ""
    stat_asserts = ""
    if z.get("type") == "MINION":
        stats_line = f"{z['cost']} 费 {z['attack']}/{z['health']} 的{ZH_CLASS.get(z.get('cardClass'), z.get('cardClass'))}{(' ' + z['race']) if z.get('race') else ''}随从"
        stat_asserts += (f'        MechanicProof.Check(card[GameTag.ATK] == {z["attack"]}, $"attack: {{card[GameTag.ATK]}}");\n')
        stat_asserts += (f'        MechanicProof.Check(card[GameTag.HEALTH] == {z["health"]}, $"health: {{card[GameTag.HEALTH]}}");\n')
    elif z.get("type") == "WEAPON":
        stats_line = f"{z['cost']} 费 {z['attack']}/{z['durability']} 的{ZH_CLASS.get(z.get('cardClass'), z.get('cardClass'))}武器"
        stat_asserts += (f'        MechanicProof.Check(card[GameTag.ATK] == {z["attack"]}, $"attack: {{card[GameTag.ATK]}}");\n')
        stat_asserts += (f'        MechanicProof.Check(card[GameTag.DURABILITY] == {z["durability"]}, $"durability: {{card[GameTag.DURABILITY]}}");\n')
    else:
        stats_line = f"{z['cost']} 费的{ZH_CLASS.get(z.get('cardClass'), z.get('cardClass'))}{ '法术' if z.get('type') == 'SPELL' else z.get('type', '').lower() }"
    zh_text = re.sub(r"<[^>]+>|\n", "", z.get("text") or "无文本")
    data = dict(id=card_id, dbf=z["dbfId"], fp=row["fp"], zh_name=z["name"], en_name=e.get("name", card_id),
                cls_name=class_name(card_id, en), slug=slug(e.get("name")), stats_line=stats_line,
                zh_text=zh_text, cost=z.get("cost", 0), stat_asserts=stat_asserts)
    card_path = LEAGUE / f"{card_id}.cs"
    proof_path = PROOFS / f"{card_id}.cs"
    for path, template in ((card_path, CARD_TEMPLATE), (proof_path, PROOF_TEMPLATE)):
        if path.exists():
            print(f"  {path.relative_to(ROOT).as_posix()}: 已存在, 不覆盖")
        else:
            path.write_text(template.format(**data), encoding="utf-8", newline="\n")
            print(f"  写了 {path.relative_to(ROOT).as_posix()}")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("ids", nargs="+", help="card ID(s)")
    ap.add_argument("--skeleton", action="store_true", help="按标准形式落卡文件和 proof 的骨架")
    args = ap.parse_args(argv)
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, OSError):
        pass
    zh, en = load_tables()
    rows = load_rows()
    tokens = load_tokens()
    registry = scan_registry()
    for card_id in args.ids:
        if args.skeleton:
            skeleton(card_id, zh, en, rows)
        else:
            print(brief_one(card_id, zh, en, rows, tokens, registry))
            taken = taken_on_origin(card_id)
            if taken is True:
                print(f"  origin/main: 已被占用 (git grep 命中) -> 跳过并报告, 不写这张卡")
            elif taken is False:
                print(f"  origin/main: 没有占用, 可以写")
            else:
                print("  origin/main: 查不了 (git/网不可用), 落笔前手工再查一次")
    return 0


if __name__ == "__main__":
    sys.exit(main())
