using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 神圣佳酿（VAC_916）：「使一个角色获得圣盾。（还剩3杯！）」
    /// 三杯是三张连着的法术：VAC_916（还剩 3 杯）打出后把 VAC_916t2（还剩 2 杯）加进手牌，t2 打出后加 VAC_916t3
    /// （最后一杯），t3 打出后就不再生成了。三张的效果一样：给任意一个角色（随从或英雄，任意一方）圣盾。
    /// 已有圣盾的角色再给一次不变，但下一杯照加。手牌满了下一杯加不进来。
    /// </summary>
    internal static class DivineBrew
    {
        internal const int DbfId = 106433;
        internal const int SecondDbfId = 107066;
        internal const int LastDbfId = 107069;
        internal const string SecondId = "VAC_916t2";
        internal const string LastId = "VAC_916t3";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cc49030418be）。
        [LeagueCard("VAC_916", 106433, Version = "cc49030418be")]
        internal static void Configure(Card card) => Configure(card, SecondId);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e007ffae9376）。
        [LeagueCard("VAC_916t2", 107066, Version = "e007ffae9376")]
        internal static void ConfigureSecond(Card card) => Configure(card, LastId);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0f9ccb1005fe）。
        [LeagueCard("VAC_916t3", 107069, Version = "0f9ccb1005fe")]
        internal static void ConfigureLast(Card card) => Configure(card, null);

        // next 是打完这一杯后加进手牌的下一杯；最后一杯没有下一杯。
        private static void Configure(Card card, string next)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            var tasks = new List<ISimpleTask> { ComplexTask.DivineShield(EntityType.TARGET) };
            if (next != null) tasks.Add(new AddCardTo(next, EntityType.HAND));
            card.Power = new Power { PowerTask = ComplexTask.Create(tasks.ToArray()) };
        }
    }
}
