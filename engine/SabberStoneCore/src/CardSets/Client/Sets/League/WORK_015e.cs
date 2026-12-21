using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 售出（WORK_015e，dbf 111554）：精魂商贩的附魔，「法力值消耗减少（6）点。」
    /// </summary>
    internal static class SpiritPeddlerEnchant
    {
        [LeagueCard("WORK_015e", 111554, Version = "4dffe84dbf17")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(6)) };
        }
    }
}
