using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class HandOfInfinity
    {

        [LeagueCard("END_012e", 121152, StandardModule = true)]
        internal static void ConfigureSetter(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
