using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BeaststalkerTavish
    {

        // AV_113t2e「冰冻」（dbf 67806）：「费用加（4）点。」
        [LeagueCard("AV_113t2e", 67806, Version = "c9972e8d12b1")]
        internal static void ConfigureFreezingEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AddCost(4)) };
        }
    }
}
