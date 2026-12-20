using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 农夫（SW_319）：「在你的回合开始时，抽一张牌。」回合开始触发（只认自己的回合）抽一张。
    /// </summary>
    internal static class Peasant
    {
        internal const int DbfId = 64372;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 71dfaebf35ee）。
        [LeagueCard("SW_319", 64372, Version = "71dfaebf35ee")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new DrawTask(1)
                }
            };
        }
    }
}
