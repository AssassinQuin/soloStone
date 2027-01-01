using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TheFinsBeyondTime
    {

        [LeagueCard("TIME_706",120774, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>TemporaryRules.SwapStartingHand((IPlayable)s)) };
        }
    }
}
