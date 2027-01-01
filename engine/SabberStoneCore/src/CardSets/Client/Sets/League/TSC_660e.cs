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
    internal static partial class NellieTheGreatThresher
    {

        [LeagueCard("TSC_660e", 76901, StandardModule = true)]
        internal static void Fee(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.COST, EffectOperator.SET, 1)) };
        }
    }
}
