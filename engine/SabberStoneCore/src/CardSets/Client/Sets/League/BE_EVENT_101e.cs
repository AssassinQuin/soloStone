using SabberStoneCore.Enchants;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ArrivalOfTheTitans
    {

        [LeagueCard("BE_EVENT_101e", 132672, StandardModule = true)]
        internal static void ConfigureWatch(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
