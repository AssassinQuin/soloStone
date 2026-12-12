using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 持枪要挟（WW_411，dbf 100936）：1 费潜行者法术。「发现一张另一职业的具有快速射击的牌。」
    /// 池按 OfflinePool 特性为这张牌登记：另一职业（不含中立）、带快速射击标签（2905）的牌；联赛对局里这个池是
    /// 整个狂野池里有行为的可收集牌。发现走引擎的发现续接（DecisionSpellTask + DiscoverThenContinueTask），
    /// 选中的牌从搁置区进手牌。
    /// </summary>
    internal static class StickUp
    {
        internal const int DbfId = 100936;

        // 快速射击是标签 2905，引擎的 GameTag 里没有它。
        internal static readonly OfflinePoolFilter QuickdrawCards = new OfflinePoolFilter(
            classMode: PoolClassMode.OtherClass, keyword: (GameTag)2905);

        [OfflinePool("WW_411", 100936)]
        internal static PoolRequirement[] Pools() => new[] {
            new PoolRequirement("other-class-quickdraw-card", QuickdrawCards, new[] { "ROGUE" })
        };

        [LeagueCard("WW_411", 100936, Version = "00ae9466c280")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ww-411-stick-up/v1",
                new DiscoverThenContinueTask(QuickdrawCards, recipeDbfId: DbfId), ToHand) };
        }

        private static readonly ISimpleTask ToHand = new CustomTask((g, c, s, t, k) => {
            var chosen = k.Playables?.LastOrDefault();
            if (chosen != null && chosen.Zone == c.SetasideZone) Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
        });
    }
}
