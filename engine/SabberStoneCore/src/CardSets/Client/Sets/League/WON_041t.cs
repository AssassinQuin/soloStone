// 开启黑暗之门（WON_041t）从对局随机池获取两张传说随从。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class OpeningTheDarkPortal
    {
        [LeagueCard("WON_041t", 103177, Version = "6efee218acd2")]
        internal static void Configure(Card card)
        {
            var gain = ComplexTask.Create(
                new RandomCardTask(CardType.MINION, CardClass.INVALID, rarity: Rarity.LEGENDARY),
                new AddStackTo(EntityType.HAND));
            ChromieTimehopper.ConfigureEpoch(card, ComplexTask.Repeat(gain, 2));
        }
    }
}
