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
    /// 寻物解谜（TOY_037，dbf 102449）：2 费法术。「发现一张奥秘牌，将其法力值消耗变为（1）点。」
    /// 奥秘池照发现的老规矩（本职业加中立），回答后选中的那张照 EmberscarredWhelp 的路子
    /// 从备选区搬进手牌，费用置 1 走 CostRules.AddModifier（永久）。
    /// </summary>
    internal static class HiddenObjects
    {
        internal const int DbfId = 102449;

        /// <summary>奥秘池：本职业加中立的奥秘（实体上 SECRET == 1）。</summary>
        internal static readonly OfflinePoolFilter SecretPool =
            new OfflinePoolFilter(classMode: PoolClassMode.ControllerAndNeutral, keyword: GameTag.SECRET);


        [OfflinePool("TOY_037", 102449)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("secret", SecretPool, new[] { "MAGE" }) };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5c31a6d80ce5）。
        [LeagueCard("TOY_037", 102449, Version = "5c31a6d80ce5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Suspendable("league/toy-037-hidden-objects/v1",
                new DiscoverThenContinueTask(SecretPool),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null) return;
                    Generic.RemoveFromZone(c, chosen);
                    Generic.AddHandPhase(c, chosen);
                    CostRules.AddModifier((Playable)chosen, EffectOperator.SET, 1);
                })) };
        }
    }
}
