using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鼓舞（WON_014）：「抉择：获得一个空的法力水晶；或者抽一张牌。」
    /// 抉择的两个选项是衍生法术 WON_014s（水晶）和 WON_014s2（抽牌），编号是卡表里的；
    /// 引擎的约定是 &lt;ID&gt;a、&lt;ID&gt;b，卡表里没有这两个编号，所以这张牌在自己的 Configure 里声明实际的选项牌。
    /// 效果写在选项牌上，打出时由引擎的抉择分派。
    /// </summary>
    internal static class Invigorate
    {
        internal const int DbfId = 102537;
        internal const int CrystalDbfId = 102994;
        internal const int DrawDbfId = 102996;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 993b3e43233e）。
        [LeagueCard("WON_014", 102537, Version = "993b3e43233e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 抉择牌自己没有效果，效果在两个选项牌上；选项牌照卡面的顺序声明。
            card.Power = new Power();
            card.ChooseOneOptions = new[] { "WON_014s", "WON_014s2" };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 766a89c26b35）。
        [LeagueCard("WON_014s", 102994, Version = "766a89c26b35")]
        internal static void ConfigureCrystal(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new ManaCrystalEmptyTask(1) };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 83abf62f66b3）。
        [LeagueCard("WON_014s2", 102996, Version = "83abf62f66b3")]
        internal static void ConfigureDraw(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DrawTask(1) };
        }
    }
}
