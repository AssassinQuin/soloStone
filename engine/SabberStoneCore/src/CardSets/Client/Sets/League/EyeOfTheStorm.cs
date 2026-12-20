using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 风暴之眼（YOD_041）：「召唤三个 5/6 并具有嘲讽的元素。过载：（3）」
    /// 召唤走 SummonTask（衍生物 Stormblocker，YOD_041t），过载（3）来自卡表标签，引擎自己结。
    /// </summary>
    internal static class EyeOfTheStorm
    {
        internal const int DbfId = 56292;
        internal const int TokenDbfId = 56291;   // YOD_041t

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 835cf1427861）。
        [LeagueCard("YOD_041", 56292, Version = "835cf1427861")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("YOD_041t", 3) };
        }
    }

    /// <summary>
    /// 拦路风暴（YOD_041t）：风暴之眼召唤的 5/6 嘲讽元素，白板衍生物（嘲讽、种族来自卡表）。
    /// </summary>
    internal static class Stormblocker
    {
        internal const int DbfId = 56291;
        internal const string Id = "YOD_041t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 78332a998e55）。
        [LeagueCard("YOD_041t", 56291, Version = "78332a998e55")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
