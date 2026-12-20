using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 安息（VAC_457）：「每个玩家分别召唤其在本局对战中死亡的法力值消耗最高的随从。」
    /// 先施法者、后对手。各自的候选是本局死过的自己的随从（对局历史事实，引擎的 FriendlyDeaths），
    /// 取死时费用最高的那些；并列时随机选一个死亡事件。召唤走引擎的 SummonRecordedDeath（复活类效果共用：
    /// 实体还在墓地里就带着可带回的状态复活，不在了按死时的定义建）。没有死过的随从、或战场已满，那一边就不召唤。
    /// </summary>
    internal static class RestInPeace
    {
        internal const int DbfId = 109260;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 57ab218b5fad）。
        [LeagueCard("VAC_457", 109260, Version = "57ab218b5fad")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) => {
                    foreach (var player in new[] { c, c.Opponent })
                    {
                        var deaths = g.HistoryFacts.Query.FriendlyDeaths(player.Id).ToArray();
                        if (deaths.Length == 0 || player.BoardZone.IsFull) continue;
                        int highest = deaths.Max(death => death.CostAtDeath);
                        var tied = deaths.Where(death => death.CostAtDeath == highest).ToArray();
                        var chosen = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
                        if (tied.Length > 1) g.OnRandomHappened(true);
                        ComplexTask.SummonRecordedDeath(player, s, chosen);
                    }
                })
            };
        }
    }
}
