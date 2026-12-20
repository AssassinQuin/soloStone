using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 潮汐之池（VAC_522，dbf 106373）：3 费地标（冷却 2，数字来自 facts）。「发现一张法力值消耗
    /// 小于或等于（3）点的法术牌。在你施放一个法术后，重新开启本地标。」激活开常规发现
    /// （本职业加中立、费用 (3) 以下的法术池），选中的一张进手牌；施放法术后把地标重新开启
    /// （LocationRules.Reopen：冷却和 exhausted 都清掉），只算自己施放的。
    /// </summary>
    internal static class TidePools
    {
        internal const int DbfId = 106373;

        /// <summary>费用 (3) 或更低的法术，本职业加中立。</summary>
        internal static readonly OfflinePoolFilter SpellPool = new OfflinePoolFilter(
            classMode: PoolClassMode.ControllerAndNeutral, type: CardType.SPELL, maxCost: 3);


        [OfflinePool("VAC_522", 106373)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("cheap-spell", SpellPool, new[] { "MAGE" }) };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4462bc3744f1）。
        [LeagueCard("VAC_522", 106373, Version = "4462bc3744f1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                LocationActivation = new LocationActivation {
                    Target = LocationTargetKind.None,
                    Task = StateTaskList.Suspendable("league/vac-522-tide-pools/v1",
                        new DiscoverThenContinueTask(SpellPool),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var chosen = k.Playables?.LastOrDefault();
                            if (chosen == null) return;
                            Generic.RemoveFromZone(c, chosen);
                            Generic.AddHandPhase(c, chosen);
                        })) },
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    FastExecution = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Model.Entities.BoardObject location && location.Zone == c.BoardZone)
                            Actions.LocationRules.Reopen(location);
                    })
                }
            };
        }
    }
}
