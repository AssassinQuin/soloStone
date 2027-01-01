using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DukeOfBelow
    {
        [LeagueCard("CATA_493",122713, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;card.ConsumesHistory=true;
            card.Power=new Power { Aura=new DiscardScalingAura() };
        }
    }
}
