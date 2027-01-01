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

        // ------------------------------------------------------------------ AV_113p 召唤宠物

        [LeagueCard("AV_113p", HeroPowerDbfId, Version = "6b6fc528cfce")]
        internal static void ConfigureSummonPet(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack)
                => SummonCompanions(game, controller, source, 1)) };
        }
    }
}
