using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 农场小助手（WW_358，dbf 100627）：3 费 4/3 的死亡骑士普通亡灵随从。卡表文本
    /// 「战吼：发现一张亡灵牌。快枪：其法力值消耗减少（2）点。」
    /// 规则出处（Hearthstone Wiki 的 Farm Hand 页，2026-12-19 下载原页读过）：页面没有备注一节，补丁记录
    /// 只有 28.0.0.189017（2023-11-07）「Added.」；Wiki tags 有 Discover、Generate、Decrement cost。
    /// 「发现一张亡灵牌」是按种族发现的池（Discover 类：自己职业加中立），战吼里挂起一个带发现的决策战吼
    /// （DecisionBattlecryTask + DiscoverThenContinueTask，多彩龙卵同一条路），选中的牌从搁置区进手牌。
    /// 快枪（KeywordRules.Quickdraw：这张牌是这一回合进的手牌并且从手里打出）成立时选中的牌永久减 2 费
    /// （CostRules.AddModifier，公诉人法槌同一条路）。快枪的判定放在发现之前的一步里记到栈上（Number1）：
    /// 打出在发现挂起等待回答的期间离开了打出作用域，「正在打出」的事实读不到续接里的那段。
    /// 发现选完手牌满烧掉，烧掉的牌不减费。
    /// </summary>
    internal static class FarmHand
    {
        internal const int DbfId = 100627;

        // 发现的池：亡灵牌（Discover 类：自己职业加中立；类型不限，卡面只说「亡灵」）。
        internal static readonly OfflinePoolFilter UndeadCards = OfflinePoolFilter.Discover(race: Race.UNDEAD);

        [OfflinePool("WW_358", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("discovered-undead", UndeadCards, new[] { "DEATHKNIGHT" }, destination: PoolDestination.Hand)
        };

        [LeagueCard("WW_358", DbfId, Version = "b7cd78c1c067")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("league/ww-358-farm-hand/v1",
                    new CustomTask((g, c, s, t, stack) =>
                        stack.Number1 = KeywordRules.Quickdraw((IPlayable)s) ? 1 : 0),
                    new DiscoverThenContinueTask(UndeadCards, recipeDbfId: DbfId),
                    ToHandAndReduce),
            };
        }

        private static readonly ISimpleTask ToHandAndReduce = new CustomTask((g, c, s, t, stack) => {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != c.SetasideZone) return;
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            if (chosen.Zone == c.HandZone && stack.Number1 == 1)
                CostRules.AddModifier((Playable)chosen, EffectOperator.SUB, 2);
        });
    }
}
