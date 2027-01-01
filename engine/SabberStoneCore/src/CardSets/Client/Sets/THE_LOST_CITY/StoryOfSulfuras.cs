using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class StoryOfSulfuras
    {
        [LeagueCard("TLC_632", 117874, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => BasicHeroPowerRules.SwapForTwoUses(c, s)) };
        }
        [LeagueCard("TLC_632t2", 119640, StandardModule = true)]
        internal static void ConfigureLastPower(Card card) => ConfigurePower(card);
        [LeagueCard("TLC_632t", 119639, StandardModule = true)]
        internal static void ConfigurePower(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 8) };
        }
    }
}
