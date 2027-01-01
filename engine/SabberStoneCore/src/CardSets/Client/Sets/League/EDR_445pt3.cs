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
    internal static partial class BlessingOfTheDragon
    {
        [LeagueCard("EDR_445pt3", 114070, StandardModule = true)]
        internal static void ConfigurePortal(Card card)
        {
 card.Implemented = true;
            var effect = new CustomTask((g, c, s, t, stack) => {
                stack ??= new TaskStack();
                stack.Number = BasicHeroPowerRules.PortalMagnitude(c);
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                var chosen = ctx.PickRandomCard(Pool(), PoolCostBinding.StackNumber, 114070);
                if (chosen != null) ctx.Summon(chosen.Id);
            });
            card.Power = new Power { PowerTask = effect, TopdeckTask = new CustomTask((g, c, s, t, stack) => {
                new PlayTask(PlayType.SPELL).Process(g, c, s, null, new TaskStack { Playables = new[] { (IPlayable)s } });
                new DrawTask().Process(g, c, s, null);
            }) };
        }
    }
}
