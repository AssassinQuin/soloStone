using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Watfin
    {
        [LeagueCard("JAIL_EVENT_100", 129959, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask(StateTaskList.Suspendable("event/watfin/v1",
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover), new CustomTask(Chosen))) };
        }
    }
}
