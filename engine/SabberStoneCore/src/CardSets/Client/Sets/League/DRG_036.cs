// 蜡烛巨龙的亡语把巨龙的蜡烛洗回己方牌库。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Waxadred
    {
        [LeagueCard("DRG_036", 55104, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new AddCardTo("DRG_036t", EntityType.DECK) };
        }
    }
}
