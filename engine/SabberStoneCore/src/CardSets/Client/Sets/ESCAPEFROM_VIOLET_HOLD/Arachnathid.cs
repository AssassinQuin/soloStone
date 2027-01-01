using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Arachnathid
    {
        [LeagueCard("JAIL_459", 127996, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD, "JAIL_459e") };
        }
        [LeagueCard("JAIL_459e", 127997, StandardModule = true)]
        internal static void ConfigureVenom(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.POISONOUS, EffectOperator.ADD, 1)) };
        }
    }
}
