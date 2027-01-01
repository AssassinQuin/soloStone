// 逃离敦霍尔德（WON_041t3）从对局随机池获取两张法术。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class EscapeFromDurnholde
    {
        [LeagueCard("WON_041t3", 103180, Version = "dcbad2241da8")]
        internal static void Configure(Card card)
        {
            var gain = ComplexTask.Create(
                new RandomCardTask(CardType.SPELL, CardClass.INVALID),
                new AddStackTo(EntityType.HAND));
            ChromieTimehopper.ConfigureEpoch(card, ComplexTask.Repeat(gain, 2));
        }
    }
}
