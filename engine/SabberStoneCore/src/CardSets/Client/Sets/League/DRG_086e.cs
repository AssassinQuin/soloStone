using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 蛋里有什么？（DRG_086e，dbf 59721）：「It's a mystery...」只是多彩龙卵（DRG_086）的记号附魔，没有数值。
    /// 自带定义里它没有行为，这里点亮 Implemented 并配一份空 Power；数值已由基文件刷新写成卡表值
    /// （2026-12-21 双版本退役，本文件就是它唯一的行为）。
    /// </summary>
    internal static class ChromaticEggEnchant
    {
        [LeagueCard("DRG_086e", 59721, Version = "04719423f93c", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
