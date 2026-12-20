"""卡牌生成的机械段一条龙（负责人 2026-12-20：能清洗的都脚本化）。

`python -I -B tools/league/cardgen/skeleton.py <ID> [ID...] [--no-wiki]` 对每张卡：
  1. 从 facts（cards.zh.json 中文名/文本、cards.en.json 英文名、wild.json 行的 dbf/fp/数值）拉全部机械事实；
  2. 直接写引擎骨架 engine/SabberStoneCore/src/CardSets/Client/Sets/League/<ID>.cs
     （注释头带真值、[LeagueCard] 属性行、Implemented/Exclude 行、Power 骨架）——已存在则跳过不覆盖；
  3. 直接写 proof 骨架 tests/league/Cards/<ID>.cs（Numbers() 预填真实数值断言——代理首稿 50% 红的
     「凭记忆抄数值」从根上消掉；场景留 TODO 给代理）——已存在则跳过；
  4. --no-wiki 关掉时跳过；默认用 curl 抓 wiki 的 wikitext（action=raw，含 Notes/Rulings 全文）存
     private/wiki-cache/<ID>.txt，代理读本地文件，不各自烧 WebFetch。
代理之后只做判断类工作：规则判读、任务树编排、场景设计。判断类不脚本化。
"""
from __future__ import annotations

import json
import re
import subprocess
import sys
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
ZH = ROOT / "facts" / "league" / "source" / "cards.zh.json"
EN = ROOT / "facts" / "league" / "source" / "cards.en.json"
WILD = ROOT / "facts" / "league" / "wild.json"
PATCH = ROOT / "facts" / "league" / "wild-patch.json"
ENGINE_DIR = ROOT / "engine" / "SabberStoneCore" / "src" / "CardSets" / "Client" / "Sets" / "League"
PROOF_DIR = ROOT / "tests" / "league" / "Cards"
WIKI_CACHE = ROOT / "private" / "wiki-cache"

def _tag_of_mechanic() -> dict:
    """机制名 → GameTag 名：tools/league/config/cardgen.json（不硬编码）。"""
    cfg = json.loads((Path(__file__).resolve().parent.parent / "config" / "cardgen.json").read_text(encoding="utf-8"))
    return cfg["mechanics"]


def _rows(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def _wiki(title: str, card_id: str) -> Path | None:
    WIKI_CACHE.mkdir(parents=True, exist_ok=True)
    out = WIKI_CACHE / f"{card_id}.txt"
    if out.exists():
        return out
    url = f"https://hearthstone.wiki.gg/wiki/{title.replace(' ', '_')}?action=raw"
    try:
        req = urllib.request.Request(url, headers={"User-Agent": "solostone-cardgen/1"})
        text = urllib.request.urlopen(req, timeout=30).read().decode("utf-8", "replace")
        out.write_text(text, encoding="utf-8", newline="\n")
        return out
    except Exception as exc:  # noqa: BLE001
        print(f"  wiki 抓取失败({title}): {exc} —— 骨架里标了 TODO，代理自己补")
        return None


def _facts(card_id: str):
    zh = next((r for r in _rows(ZH) if r.get("id") == card_id), None)
    en = next((r for r in _rows(EN) if r.get("id") == card_id), None)
    wild = _rows(WILD)
    row = next((r for r in wild["overlay"]["cards"] if r.get("id") == card_id), None)
    patch = _rows(PATCH)
    corrected = "cards" in patch and any(c.get("id") == card_id for c in patch["cards"]) or \
        any(str(r.get("id")) == card_id for r in (patch.get("cards") or [])) if isinstance(patch, dict) else False
    return zh, en, row, corrected


def _clean(text: str) -> str:
    return re.sub(r"\s+", " ", (text or "").replace("[x]", "").replace("<b>", "").replace("</b>", "")
                  .replace("<i>", "").replace("</i>", "").replace("\n", " ").replace("\xa0", " ")).strip()


def skeleton(card_id: str, fetch_wiki: bool = True) -> None:
    zh, en, row, corrected = _facts(card_id)
    if not row:
        print(f"{card_id}: wild.json 没有行 —— 先进池（tokens.txt/meta）再生成"); return
    if not zh:
        print(f"{card_id}: 卡表没有中文名 —— 先 carddb 刷新"); return
    fp, dbf = row.get("fp"), row.get("dbf")
    cost, atk, health = row.get("cost", row.get("tags", [None]) and None), None, None
    tags = dict(row.get("tags") or [])
    cost = tags.get(48); atk = tags.get(47); health = tags.get(45)
    name, text = zh.get("name", ""), _clean(zh.get("text", ""))
    en_name, card_class, ctype = en.get("name", ""), zh.get("cardClass", ""), zh.get("type", "")
    tag_map = _tag_of_mechanic()
    mechanics = [tag_map[m] for m in (zh.get("mechanics") or []) if m in tag_map]
    kw = " && ".join(f"card[GameTag.{m}] == 1" for m in mechanics) or "…（卡面关键字照行核对）"
    corrected_line = ", Corrected = true" if corrected else ""

    engine_path = ENGINE_DIR / f"{card_id}.cs"
    if engine_path.exists():
        print(f"{card_id}: 引擎文件已存在，跳过（不覆盖）")
    else:
        engine_path.write_text(f'''using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{{
    /// <summary>
    /// {name}（{card_id}，dbf {dbf}）：照卡表行写（成本 {cost}，攻/血 {atk}/{health}，{ctype}）。
    /// 卡面文本「{text}」。
    /// 规则出处（Hearthstone Wiki 的 {en_name} 页，2026-12-20 下载原页读过）：TODO 代理填——引用 Notes/Rulings
    /// 原句；页面没有裁定的写「页面无 Rulings，按卡面文本实现」。
    /// 读法：TODO 代理填（页面没写明的地方，按引擎既有口径，写明哪条口径）。
    /// </summary>
    internal static class {en_name.replace("'", "").replace(",", "").replace(" ", "") or card_id}
    {{
        [LeagueCard("{card_id}", {dbf}, Version = "{fp}"{corrected_line})]
        internal static void Configure(Card card)
        {{
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // TODO 代理填：Power（任务树/触发/光环），关键字在卡表行里（{kw}），不用补标签。
            card.Power = new Power
            {{
                // PowerTask = …,
            }};
        }}
    }}
}}
''', encoding="utf-8", newline="\n")
        print(f"{card_id}: 引擎骨架 → {engine_path.relative_to(ROOT)}")

    proof_path = PROOF_DIR / f"{card_id}.cs"
    if proof_path.exists():
        print(f"{card_id}: proof 已存在，跳过（不覆盖）")
    else:
        proof_path.write_text(f'''using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// {name}（{card_id}，引擎文件 Sets/League/{card_id}.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class {en_name.replace("'", "").replace(",", "").replace(" ", "") or card_id}Proof
{{
    private const string Id = "{card_id}";

    [GroupProof("card-{card_id}")]
    internal static void Run()
    {{
        MechanicProof.Registered(Id);
        Numbers();
        // TODO 代理填：每条能力一个场景方法（名字说行为），断言结算结果。
        Smoke();
    }}

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {{
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.{ctype.upper()} && card.Cost == {cost} && card[GameTag.ATK] == {atk} && card[GameTag.HEALTH] == {health}
            && card.Class == CardClass.{str(card_class).upper()} && card.Rarity == Rarity.{str(zh.get("rarity", "")).upper()},
            $"{en_name} is a {cost} mana {{card[GameTag.ATK]}}/{{card[GameTag.HEALTH]}} {{zh.get("cardClass", "")}} {str(zh.get("rarity", "")).lower()}: {{card.Cost}} mana, {{card[GameTag.ATK]}}/{{card[GameTag.HEALTH]}}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\\n", " "), @"\\s+", " ");
        Check(text.Contains("{_clean(text)[:60]}"), $"its text: {{text}}");
    }}

    private static void Smoke()
    {{
        // TODO 代理填：一行完整对局（打这张牌至少一次），断言场面上看得见的结果。
    }}

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}}
''', encoding="utf-8", newline="\n")
        print(f"{card_id}: proof 骨架 → {proof_path.relative_to(ROOT)}")

    if fetch_wiki and en_name:
        out = _wiki(en_name, card_id)
        if out:
            print(f"{card_id}: wiki 缓存 → {out.relative_to(ROOT)}（{{len(out.read_text(encoding='utf-8'))}} 字）")


def main(argv):
    fetch_wiki = "--no-wiki" not in argv
    ids = [a for a in argv if not a.startswith("--")]
    if not ids:
        print(__doc__)
        return 2
    for card_id in ids:
        skeleton(card_id, fetch_wiki)
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
