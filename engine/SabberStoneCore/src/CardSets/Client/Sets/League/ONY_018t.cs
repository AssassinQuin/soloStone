using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CoreBoomkin
    {
        [LeagueCard("ONY_018t", 71264, StandardModule = true)]
        internal static void ConfigureHeal(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new HealTask(8, EntityType.HERO) };
        }
    }
}
