using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 小丑出没（TID_004e2，dbf 77567）：「法力值消耗减少（2）点。」小丑鱼的车手牌光环带到鱼人牌上的减费附魔。
    /// </summary>
    internal static class ClownfishDiscount
    {
        [LeagueCard("TID_004e2", 77567, Version = "897d6dae05d1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
        }
    }
}
