using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 黑暗主教本尼迪塔斯（SW_448）：「对战开始时：如果你的套牌中所有法术牌都是暗影法术牌，则进入暗影形态。」
    /// 走引擎的对战开始规则（StartOfGameRules）：开局先记下牌库里的这张牌，双方换完牌之后结算，开场手牌里的不算。
    /// 结算时看当时的牌库（换牌之后）：牌库里一张非暗影的法术都没有就进入暗影形态——一张法术都没有也算，
    /// 条件说的是「所有法术都是暗影」。进入暗影形态 = 英雄技能换成暗影形态给的那一个（EX1_625t，造成 2 点伤害），
    /// 换技能走引擎的 ReplaceHeroPower。
    /// </summary>
    internal static class DarkbishopBenedictus
    {
        internal const int DbfId = 64443;
        internal const string ShadowformHeroPower = "EX1_625t";

        // 牌库里有没有非暗影的法术。
        internal static bool HasOnlyShadowSpells(Controller controller) =>
            !controller.DeckZone.Any(p => p.Card.Type == CardType.SPELL && !LeagueSpellSchool.IsShadow(p));

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9f3a158c16ca）。
        [LeagueCard("SW_448", 64443, Version = "9f3a158c16ca")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            StartOfGameRules.Declare(card, source => {
                var controller = source.Controller;
                if (!HasOnlyShadowSpells(controller)) return;
                new ReplaceHeroPower(Cards.FromId(ShadowformHeroPower)).Process(controller.Game, controller, source, null, null);
            });
            card.Power = new Power();
        }
    }
}
