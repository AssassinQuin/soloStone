using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 星际研究员（GDB_728，dbf 110610）：2 费 2/2 德莱尼。「战吼，法术迸发：抽一张圣契。」
    /// 战吼和法术迸发是同一个效果，法术迸发走 Actions/SpellburstRules。抽圣契用引擎的按条件抽牌
    /// （EffectContext.DrawWhere）：从牌库里随机抽一张圣契，牌库里没有圣契就不抽、不吃疲劳。
    /// 圣契是标签 1546，卡表的行里不带：卡在自己的文件里申报牌族（FamilyRules，E21），这里只问它。
    /// 2026-12-13 之前这里按卡牌 ID 列了七张（正义、希望、智慧、明澈、神性、信仰、审判）。
    /// </summary>
    internal static class InterstellarResearcher
    {
        private static ISimpleTask DrawALibram() => EffectContext.Task(ctx => {
            ctx.DrawWhere(card => FamilyRules.Is(card, CardFamily.Libram));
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
