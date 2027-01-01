using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Anubarak
    {

        [LeagueCard("WON_076t", NerubianDbfId, Version = "6c3f35256750")]
        internal static void ConfigureNerubian(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("WON_076", SummonSide.DEATHRATTLE)),
            };
        }
    }
}
