using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 源质晶簇（DEEP_030，dbf 102435）：「战吼，亡语：抽一张牌，并对你的英雄造成 2 点伤害。」
    /// 战吼和亡语同一段：抽一张（牌库空就空转），再对自己的英雄打 2 点（不吃法强——随从效果）。
    /// </summary>
    internal static class ElementiumGeode
    {
        internal const int DbfId = 102435;

        private static readonly ISimpleTask Pulse = ComplexTask.Create(
            new DrawTask(1),
            new DamageTask(2, EntityType.HERO));

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c0b095c7b9b0）。
        [LeagueCard("DEEP_030", 102435, Version = "c0b095c7b9b0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = Pulse, DeathrattleTask = Pulse };
        }
    }
}
