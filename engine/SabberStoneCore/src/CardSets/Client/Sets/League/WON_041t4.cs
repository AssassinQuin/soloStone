// 净化斯坦索姆（WON_041t4）的范围伤害包含对手英雄，并计入法术伤害加成。
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class CullingOfStratholme
    {
        [LeagueCard("WON_041t4", 103181, Version = "a3b6bd8d52bc")]
        internal static void Configure(Card card)
        {
            ChromieTimehopper.ConfigureEpoch(card, new DamageTask(2, EntityType.ENEMIES, spellDmg: true));
        }
    }
}
