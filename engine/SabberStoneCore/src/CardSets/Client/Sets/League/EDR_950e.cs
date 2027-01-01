using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class SharpEyedLookout
    {
        [LeagueCard("EDR_950e", 122548, StandardModule = true)]
        internal static void Discount(Card card)
        {
 card.Implemented = true; card.Power = new Power();
        }
    }
}
