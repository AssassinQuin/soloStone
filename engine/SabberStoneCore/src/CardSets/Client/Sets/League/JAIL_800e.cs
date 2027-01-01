using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MugZee
    {
        [LeagueCard("JAIL_800e", 126417, StandardModule = true)]
        internal static void Discount(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) {
                Restless = true, Condition = new SelfCondition(p => p is Minion
                    && p.Controller.HeroPowers.Any(h => h.Card.Id == "JAIL_800hp1")
                    && p.Game.HistoryFacts.Query.TurnsTaken(p.Controller.Id) >= 3
                    && p.Controller.NumMinionsPlayedThisTurn == 0)
            } };
        }
    }
}
