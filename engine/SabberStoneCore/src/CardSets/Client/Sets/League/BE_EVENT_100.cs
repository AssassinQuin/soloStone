using SabberStoneCore.Enchants;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ArrivalOfTheOldGods
    {
        [LeagueCard("BE_EVENT_100", 132669, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                ArrivalRules.Resolve(g, c, (IPlayable)s, CardType.MINION, 5, "BE_EVENT_100e");
            }) };
        }
    }
}
