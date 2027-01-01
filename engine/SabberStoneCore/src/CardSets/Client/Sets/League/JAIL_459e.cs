using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Arachnathid
    {
        [LeagueCard("JAIL_459e", 127997, StandardModule = true)]
        internal static void ConfigureVenom(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.POISONOUS, EffectOperator.ADD, 1)) };
        }
    }
}
