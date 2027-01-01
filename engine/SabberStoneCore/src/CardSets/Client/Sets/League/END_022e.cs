using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TimeTwistedSeer
    {
        [LeagueCard("END_022e", 121175, StandardModule = true)]
        internal static void ConfigureSpellDamage(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)) };
        }
    }
}
