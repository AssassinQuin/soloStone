using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 接受援助（EX1_195e，dbf 60072）：库尔提拉斯教士的附魔，「+2生命值。」只作为该战吼的附魔出现。
    /// </summary>
    internal static class KulTiranChaplainEnchant
    {
        [LeagueCard("EX1_195e", 60072, Version = "31a035fc19bf")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2)) };
        }
    }
}
