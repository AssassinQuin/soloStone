using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 沼泽兽（REV_012，dbf 79557）：6 费 3/6 的中立普通随从。卡表文本「嘲讽，亡语：召唤一滩2/4并具有嘲讽的泥浆。」
    /// 规则出处（Hearthstone Wiki 的 Bog Beast 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Summon a 2/4 Muckmare with
    /// Taunt.」；补丁记录里卡面的最后一条改动是「Patch 24.0.0.145077 (2022-07-26): Added.」；页面没有备注一节。
    /// 嘲讽在定义标签里。亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，2026-12-14 下载原页读过：「Deathrattles and
    /// death-related effects take place after damage has been exchanged and minions/weapons/locations have been destroyed and removed
    /// from the board.」），所以满场时它腾出的位置正好给召唤物；召唤物落在它死掉的位置（SummonSide.DEATHRATTLE）。本体还在场上时被触发
    /// 而场已满，就不召唤：SummonTask 场满时返回 STOP，包一层条件，不挡后面的任务。
    /// </summary>
    internal static class BogBeast
    {
        [LeagueCard("REV_012", 79557, Version = "25431670f1a1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("REV_012t", SummonSide.DEATHRATTLE))
            };
        }

        // 泥浆（REV_012t）：3 费 2/4，嘲讽在定义里，没有行为。
        [LeagueCard("REV_012t", 79558, Version = "5778d29d2eff")]
        internal static void ConfigureMuckmare(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
