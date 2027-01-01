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
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Kithix
    {
        [LeagueCard("BE_090", 129824, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.PoweredUpWhen(Ready);
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/BE_090/v1",
                new ConditionTask(EntityType.SOURCE, new SelfCondition(p => ObjectiveRules.CompletedRituals(p.Controller) > 0)),
                new FlagTask(false, EffectContext.Task(_ => TaskState.STOP)),
                new DiscoverThenContinueTask("BE_090t1", "BE_090t2", "BE_090t3"),
                new CustomTask((g,c,s,t,stack) => ObjectiveRules.Install((Spell)stack.Playables.Last()))) };
        }
    }
}
