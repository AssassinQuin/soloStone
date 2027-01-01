using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class ScaledLancer
    {
        [LeagueCard("CATA_898", 123655, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.OP_BOARD, "CATA_898e") };
        }
        [LeagueCard("CATA_898e", 123656, StandardModule = true)]
        internal static void ConfigureAura(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.TAUNT, EffectOperator.ADD, 1)) };
        }
    }
}
