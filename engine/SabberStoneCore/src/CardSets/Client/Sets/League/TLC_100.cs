using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class EliseTheNavigator
    {
        [LeagueCard("TLC_100", 117762, StandardModule = true)]
        internal static void Configure(Card card)
        {
            Supported(card);
            card.PoweredUpWhen(IsEligible);
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("navigator/craft/v1",
                new DiscoverThenContinueTask(Bases), new CustomTask(SaveBase),
                new DiscoverThenContinueTask(FirstAbilities), new CustomTask(SaveFirst),
                new DiscoverThenContinueTask(SecondAbilities), new CustomTask(Finish)) };
        }
    }
}
