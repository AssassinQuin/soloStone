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
    internal static partial class ReanimateTheTerror
    {
        [LeagueCard("TLC_433t2", 119897, StandardModule = true)]
        internal static void Grave(Card card)
        {
 card.Implemented = true;
            card.Power = new Power {
                LocationActivation = new LocationActivation { Target = LocationTargetKind.Character,
                    Task = ComplexTask.Create(new DamageTask(4, EntityType.TARGET),
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE)) },
                DeathrattleTask = EffectContext.Task(ctx => { ctx.SummonAtLocation("TLC_433t"); return TaskState.COMPLETE; })
            };
        }
    }
}
