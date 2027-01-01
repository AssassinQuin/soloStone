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
    internal static partial class CultistMap
    {
        [LeagueCard("TLC_515", 117697, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("b16/cultist-map/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw)) };
        }
    }
}
