using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ScaleOfOnyxia
    {
        [LeagueCard("ONY_001t", 71299, StandardModule = true)]
        internal static void Whelp(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
