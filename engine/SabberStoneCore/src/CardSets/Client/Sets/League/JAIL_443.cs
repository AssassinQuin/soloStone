using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TheLivingPlague
    {
        [LeagueCard("JAIL_443", 126259, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true; card.Power=new Power();
        }
    }
}
