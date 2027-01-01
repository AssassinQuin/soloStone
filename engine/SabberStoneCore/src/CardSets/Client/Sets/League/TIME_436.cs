using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    internal static partial class PastConflux
    {
        [LeagueCard("TIME_436", 120544, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                RequiresFreeSlot = true,
                Task = EffectContext.Task(ctx => {
                    var picked = ctx.PickRandomCard(RandomPool(), recipeDbfId: 120544);
                    if (picked != null) ctx.SummonAtLocation(picked.Id);
                    ctx.AdvanceLocationStage("TIME_436t1");
                    return ctx.RunLegacy(new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE));
                })
            } };
        }
    }
}
