using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MiracleGrowth
    {
        [LeagueCard("TSC_656t", 78670, StandardModule = true)]
        internal static void Plant(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
