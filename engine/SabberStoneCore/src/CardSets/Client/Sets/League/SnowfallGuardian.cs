using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 雪落守护者（AV_255）：「战吼：冻结所有其他随从。」两边场上除了它自己都冻（休眠的不算）。
    /// </summary>
    internal static class SnowfallGuardian
    {
        internal const int DbfId = 67769;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f3ad64b6f5ce）。
        [LeagueCard("AV_255", 67769, Version = "f3ad64b6f5ce")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var minion in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable))
                        if (minion.Id != s.Id)
                            new SetGameTagTask(GameTag.FROZEN, 1, EntityType.TARGET).Process(g, c, s, minion, stack);
                })
            };
        }
    }
}
