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
using SabberStoneCore.CardSets.Client;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Ascendance
    {
        [LeagueCard("CATA_567e", 122965, StandardModule = true)]
        internal static void ConfigureReturn(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = ComplexTask.Create(GetCapturedCardTask.Task,
                new SummonTask(SummonSide.DEATHRATTLE)) };
        }
    }
}
