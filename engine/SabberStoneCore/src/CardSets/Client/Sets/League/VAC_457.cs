// 安息（VAC_457）：按双方随从死亡历史决定能否施放，并在结算时各自选最高费用。
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class RestInPeace
    {
        internal const int DbfId = 109260;

        /// <summary>登记安息的施放条件和双方复活结算。</summary>
        [LeagueCard("VAC_457", 109260, Version = "57ab218b5fad")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            // 任一方有随从死亡即可施放，战场空位由各方结算时分别检查。
            card.PlayAvailabilityPredicate = (controller, _) => controller.Game.HistoryFacts.Query.Deaths().Any();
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
