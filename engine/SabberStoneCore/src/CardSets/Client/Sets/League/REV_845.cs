// 不稳定的骷髅（REV_845）由 LeagueCard 登记，行为取自卡面模板。
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Card_REV_845
    {
        [LeagueCard("REV_845", 84169, Version = "724c97393652")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.ENEMIES),
                    new DamageTask(2, EntityType.STACK))
            };
        }
    }
}
