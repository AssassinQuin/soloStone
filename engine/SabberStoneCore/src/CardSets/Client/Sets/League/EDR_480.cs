using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Goldrinn
    {
        [LeagueCard("EDR_480", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[CombatRules.DoubleRace] = (int)Race.BEAST;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD,"EDR_480e") {
                Condition = new SelfCondition(m => m.Card.IsRace(Race.BEAST)) } };
        }
    }
}
