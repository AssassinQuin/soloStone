using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 疾速矿锄（DEEP_014）：「在你的英雄攻击后，抽一张牌。」
    /// 触发器挂在武器上（TriggerSource.HERO：本家英雄的攻击结束后），武器被换掉或用完就随之撤掉，之后英雄攻击不再抽牌。
    /// </summary>
    internal static class QuickPick
    {
        internal const int DbfId = 102254;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1b90d9c9992a）。
        [LeagueCard("DEEP_014", 102254, Version = "1b90d9c9992a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new DrawTask(1)
            } };
        }
    }
}
