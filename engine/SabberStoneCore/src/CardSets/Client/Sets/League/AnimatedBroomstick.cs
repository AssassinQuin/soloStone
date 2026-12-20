using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 活化扫帚（SCH_311）：「突袭，战吼：使你的其他随从获得突袭。」
    /// 它自己的突袭来自定义里的 RUSH 标签；战吼照菲尔吉尔的写法，给其他随从挂突袭
    /// （ApplyEffectTask 对睡着/疲惫的随从按突袭的规矩开一个只能打随从的窗口）。
    /// </summary>
    internal static class AnimatedBroomstick
    {
        internal const int DbfId = 59029;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cde110d17a09）。
        [LeagueCard("SCH_311", 59029, Version = "cde110d17a09")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new ApplyEffectTask(EntityType.MINIONS_NOSOURCE, Effects.Rush) };
        }
    }
}
