using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Invigorate
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 993b3e43233e）。
        [LeagueCard("WON_014", 102537, Version = "7fd737cef5c5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 抉择牌自己没有效果，效果在两个选项牌上；选项牌照卡面的顺序声明。
            card.Power = new Power();
            card.ChooseOneOptions = new[] { "WON_014s", "WON_014s2" };
        }
    }
}
