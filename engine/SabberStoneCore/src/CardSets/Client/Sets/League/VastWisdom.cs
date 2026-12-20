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
    /// 广阔智慧（RLK_546，dbf 84752）：1 费法术。「发现两张法力值消耗小于或等于（3）点的法术牌。
    /// 交换其法力值消耗。」两次发现各选一张（任意职业），第一张先经源实体上的私有标签暂存
    /// （第二次发现开选择时会清空 stack），两张都到手后各自把费用置成对方发现时的费用
    /// （CostRules.AddModifier，永久）。池里凑不齐就不开选择，什么都不发生。
    /// </summary>
    internal static class VastWisdom
    {
        internal const int DbfId = 84752;

        /// <summary>第一张的暂存槽（源实体上的私有标签，跨挂起保存实体号）。</summary>
        private const GameTag Stashed = (GameTag)32560;

        /// <summary>费用 (3) 或更低的法术，任意职业。</summary>
        internal static readonly OfflinePoolFilter SpellPool =
            OfflinePoolFilter.Random(type: CardType.SPELL, maxCost: 3);


        [OfflinePool("RLK_546", 84752)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("cheap-spell", SpellPool, new[] { "MAGE" }) };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1d13a655b1b4）。
        [LeagueCard("RLK_546", 84752, Version = "1d13a655b1b4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Suspendable("league/rlk-546-vast-wisdom/v1",
                new DiscoverThenContinueTask(SpellPool),
                new CustomTask((g, c, s, t, k) =>
                {
                    var first = k.Playables?.LastOrDefault();
                    if (first != null) s[Stashed] = first.Id;
                }),
                new DiscoverThenContinueTask(SpellPool),
                new CustomTask((g, c, s, t, k) =>
                {
                    int stashedId = s[Stashed];
                    var first = stashedId > 0 ? g.IdEntityDic[stashedId] as IPlayable : null;
                    var second = k.Playables?.LastOrDefault();
                    s[Stashed] = 0;
                    if (first == null || second == null) return;
                    foreach (var pick in new[] { first, second })
                    {
                        Generic.RemoveFromZone(c, pick);
                        Generic.AddHandPhase(c, pick);
                    }
                    int firstCost = first.Card[GameTag.COST], secondCost = second.Card[GameTag.COST];
                    CostRules.AddModifier((Playable)first, EffectOperator.SET, secondCost);
                    CostRules.AddModifier((Playable)second, EffectOperator.SET, firstCost);
                })) };
        }
    }
}
