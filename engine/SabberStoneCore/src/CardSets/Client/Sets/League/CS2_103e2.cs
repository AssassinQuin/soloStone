// 冲锋（CS2_103e2）由法术 CS2_103 施加，攻击力和冲锋随附魔一起移除。
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class ChargeEnchantment
    {
        [LeagueCard("CS2_103e2", 1713, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Charge) };
        }
    }
}
