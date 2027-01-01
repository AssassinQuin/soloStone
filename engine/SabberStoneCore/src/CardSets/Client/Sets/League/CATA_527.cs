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
    internal static partial class NespirahEnthralled
    {
        [LeagueCard("CATA_527", 122772, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power {
                LocationActivation = new LocationActivation { Target = LocationTargetKind.Character,
                    Task = ComplexTask.Create(new DamageTask(1, EntityType.TARGET),
                        new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE)) },
                DeathrattleTask = EffectContext.Task(ctx => { ctx.SummonAtLocation("CATA_527t2"); return TaskState.COMPLETE; }),
                Trigger = Fel(new CustomTask((g, c, s, t, stack) => {
                    if (s.Zone != c.BoardZone || ((IPlayable)s).ToBeDestroyed) return;
                    ((IPlayable)s).IsExhausted = false;
                    s[GameTag.EXHAUSTED] = 0; s[GameTag.LOCATION_ACTION_COOLDOWN] = 0;
                }))
            };
        }
    }
}
