using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 伸张正义（WW_365e，dbf 104990）：不许乱动的附魔，「1/1。」攻击力和生命值变为 1。
    /// </summary>
    internal static class HoldStillEnchant
    {
        [LeagueCard("WW_365e", 104990, Version = "50cd2d68e44b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) };
        }
    }
}
