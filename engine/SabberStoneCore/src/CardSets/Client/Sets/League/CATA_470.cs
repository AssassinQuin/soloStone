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
    internal static partial class VictorNefarius
    {

        [LeagueCard("CATA_470", 122778, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Entourage = new[] { "CATA_470t1" };
            card.PoweredUpWhen(HoldingDragon);
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/CATA_470/v1",
                new CustomTask((g,c,s,t,stack) => {
                    stack.Number = 0; stack.Number1 = c.HandZone.Any(h => h.Id != s.Id && h.Card.IsRace(Race.DRAGON)) ? 1 : 0;
                }),
                new DiscoverThenContinueTask(Dragons),
                new CustomTask((g,c,s,t,stack) => stack.Number = stack.Playables.LastOrDefault()?.Id ?? 0),
                new DiscoverThenContinueTask(Undead),
                new CustomTask(Finish)) };
        }
    }
}
