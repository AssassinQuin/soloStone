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
    /// 棱光元素（RLK_547，dbf 85034）：2 费随从。「战吼：发现一张任意职业的法术牌，其法力值消耗
    /// 减少（1）点。」任意职业的法术池；回答后选中的那张进手牌，费用 -1 走 CostRules 的永久修正。
    /// 战吼里挂着选择要经 DecisionBattlecryTask（PlayMinionCore 认它，挂起后等玩家作答）。
    /// </summary>
    internal static class PrismaticElemental
    {
        internal const int DbfId = 85034;

        /// <summary>任意职业的法术。</summary>
        internal static readonly OfflinePoolFilter SpellPool =
            OfflinePoolFilter.Random(type: CardType.SPELL);


        [OfflinePool("RLK_547", 85034)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("any-spell", SpellPool, new[] { "MAGE" }) };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 36b7095f876a）。
        [LeagueCard("RLK_547", 85034, Version = "36b7095f876a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/rlk-547-prismatic/v1",
                new DiscoverThenContinueTask(SpellPool),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null) return;
                    Generic.RemoveFromZone(c, chosen);
                    Generic.AddHandPhase(c, chosen);
                    CostRules.AddModifier((Playable)chosen, EffectOperator.SUB, 1);
                })) };
        }
    }
}
