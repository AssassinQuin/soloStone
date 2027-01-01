using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TinyPal
    {

        [LeagueCard("JAIL_458", 127711, StandardModule = true)]
        internal static void Configure(Card card)
        {
            ConfigureForm(card);
            card.Power.PowerTask = new DecisionBattlecryTask("client/JAIL_458/v1",
                new DiscoverThenContinueTask(Forms[0], Forms.Skip(1).ToArray()), Reload());
        }
    }
}
