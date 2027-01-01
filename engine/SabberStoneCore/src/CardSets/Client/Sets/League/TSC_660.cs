using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    internal static partial class NellieTheGreatThresher
    {
        [LeagueCard("TSC_660", 74894, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.DeclareLayout(card, new[] { 1 }, "TSC_660t");
            var steps = new List<ISimpleTask> { new CustomTask((g,c,s,t,k) => {
                k.Number = ColossalRules.AppendagesOf((Minion)s).FirstOrDefault(m => m.Card.Id == "TSC_660t")?.Id ?? 0;
            }) };
            for (int i = 0; i < 3; i++) {
                steps.Add(new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover));
                steps.Add(new CustomTask((g,c,s,t,k) => {
                    var chosen = k.Playables.LastOrDefault();
                    if (chosen != null && g.IdEntityDic.TryGetValue(k.Number, out var ship) && ship.Zone == c.BoardZone)
                        PayloadRules.StoreCard(ship, Crew, chosen.Card);
                }));
            }
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/TSC_660/crew-v1", steps.ToArray()) };
        }
    }
}
