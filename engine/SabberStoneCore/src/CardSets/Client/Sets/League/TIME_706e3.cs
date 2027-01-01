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
        [LeagueCard("TIME_706e3",123517, StandardModule = true)]
        internal static void Escrow(Card card)
 { card.Implemented=true;card.Power=new Power(); }
    }
}
