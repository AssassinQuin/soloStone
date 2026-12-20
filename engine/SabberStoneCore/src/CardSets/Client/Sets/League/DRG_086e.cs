using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 蛋里有什么？（DRG_086e，dbf 59721）：「It's a mystery...」只是多彩龙卵（DRG_086）的记号附魔，没有数值。
    /// 它在卡表的校正行里（Corrected = true）：校正版和注册表那张共用会连普通对局一起改，所以校正版要赋一个新的 Power。
    /// </summary>
    internal static class ChromaticEggEnchant
    {
        [LeagueCard("DRG_086e", 59721, Version = "04719423f93c", Corrected = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
