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
    internal static partial class PrimordialLord
    {
        // Exported annotation, not attached: printed Battlecry promises no discount.
        [LeagueCard("CATA_EVENT_000e", 126699, StandardModule = true)]
        internal static void Annotation(Card card)
        {
 card.Implemented = true; card.Power = new Power();
        }
    }
}
