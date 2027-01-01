using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MountainMap
    {
        [LeagueCard("TLC_464", 118225, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("b16/mountain-map/v1",
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover)) };
        }
    }
}
