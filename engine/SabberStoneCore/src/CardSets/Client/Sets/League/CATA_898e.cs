using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ScaledLancer
    {
        [LeagueCard("CATA_898e", 123656, StandardModule = true)]
        internal static void ConfigureAura(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.TAUNT, EffectOperator.ADD, 1)) };
        }
    }
}
