using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class KingMaluk
    {
        [LeagueCard("TIME_042", 120795, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                foreach (var held in c.HandZone.ToArray()) Generic.DiscardBlock(c, held);
                Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId("TIME_042t"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
            }) };
        }
    }
}
