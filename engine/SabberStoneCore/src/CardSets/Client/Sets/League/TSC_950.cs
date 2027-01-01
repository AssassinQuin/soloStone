using System;
using System.Linq;
using System.Collections.Generic;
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
    internal static partial class Hydralodon
    {
        [LeagueCard("TSC_950", 72935, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.Declare(card, "TSC_950t", "TSC_950t2");
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,k) => {
                foreach (var head in c.BoardZone.Interactable.Where(IsHead)) Effects.Rush.ApplyTo(head);
            }) };
        }
    }
}
