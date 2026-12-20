using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 淘金客（WW_391）：「在你的回合结束时，抽一张牌。」回合结束触发（只认自己的回合）抽一张。
    /// </summary>
    internal static class GoldPanner
    {
        internal const int DbfId = 101966;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1e507d6d9c1d）。
        [LeagueCard("WW_391", 101966, Version = "1e507d6d9c1d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_END) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new DrawTask(1)
                }
            };
        }
    }
}
