using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 淤泥喷射者（WON_128，dbf 102672）：5 费 3/6 的中立稀有随从，亡灵；这张卡后来的重印，原版是 FP1_012。
    /// 卡表文本「嘲讽，亡语：召唤一个1/2并具有嘲讽的泥浆怪。」
    /// 规则出处（Hearthstone Wiki 的 Sludge Belcher 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Summon a 1/2 Slime with
    /// Taunt.」；补丁记录里卡面的最后一条改动是「Patch 27.2.0.183876 (2023-08-22): Now has 6 health (Up from 5).」；页面没有备注一节。
    /// 嘲讽在定义标签里。亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，2026-12-14 下载原页读过：「Deathrattles and
    /// death-related effects take place after damage has been exchanged and minions/weapons/locations have been destroyed and removed
    /// from the board.」），所以满场时它腾出的位置正好给召唤物；召唤物落在它死掉的位置（SummonSide.DEATHRATTLE）。本体还在场上时被触发
    /// 而场已满，就不召唤：SummonTask 场满时返回 STOP，包一层条件，不挡后面的任务。
    /// </summary>
    internal static class SludgeBelcher
    {
        [LeagueCard("WON_128", 102672, Version = "678da01807dc")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("WON_128t", SummonSide.DEATHRATTLE))
            };
        }

        // 腐臭软泥（WON_128t）：1 费 1/2，嘲讽在定义里，没有行为。
        [LeagueCard("WON_128t", 102716, Version = "5f270b022fbd")]
        internal static void ConfigurePutridSlime(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
