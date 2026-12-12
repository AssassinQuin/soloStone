using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 星际研究者（GDB_728，dbf 110610）：2 费 2/2 德莱尼。「战吼，法术迸发：抽一张圣契。」
    /// 战吼和法术迸发是同一个效果，法术迸发走 Actions/SpellburstRules。抽圣契用引擎的按条件抽牌
    /// （EffectContext.DrawWhere）：从牌库里随机抽一张圣契，牌库里没有圣契就不抽、不吃疲劳。
    /// 圣契是标签 1546，卡表的行里不带，所以按卡牌 ID 认。
    /// </summary>
    internal static class InterstellarResearcher
    {
        // Wiki 的 Libram 一页列的七张：正义、希望、智慧、明澈、神性、信仰、审判（审判圣契是武器，也算圣契）。
        private static readonly HashSet<string> Librams = new HashSet<string>(StringComparer.Ordinal) {
            "BT_011", "BT_024", "BT_025", "GDB_137", "GDB_138", "GDB_139", "YOP_011",
        };

        private static ISimpleTask DrawALibram() => EffectContext.Task(ctx => {
            ctx.DrawWhere(card => Librams.Contains(card.Card.Id));
            return TaskState.COMPLETE;
        });

        [LeagueCard("GDB_728", 110610, Version = "a090cf47b582")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = DrawALibram(), Trigger = SpellburstRules.Trigger(DrawALibram()) };
        }
    }
}
