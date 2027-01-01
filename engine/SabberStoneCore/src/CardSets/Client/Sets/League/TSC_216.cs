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
    internal static partial class BlackwaterBehemoth
    {
        [LeagueCard("TSC_216", 72488, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.DeclareLayout(card, new[] { 1 }, "TSC_216t");
            card.Power = new Power();
        }
    }
}
