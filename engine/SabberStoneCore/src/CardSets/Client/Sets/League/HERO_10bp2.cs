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
    internal static partial class GennCursedKing
    {
        [LeagueCard("HERO_10bp2", 60483, StandardModule = true)]
        internal static void ConfigureDemonHunter(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(new AddEnchantmentTask("HERO_10bpe", EntityType.HERO), new AddEnchantmentTask("HERO_10bpe", EntityType.HERO)) };
        }
    }
}
