using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 火圈鬼母（DMF_533，dbf 61884）：6 费 6/4 的术士普通随从，恶魔。卡表文本「嘲讽，亡语：召唤两个3/2的小鬼。」
    /// 规则出处（Hearthstone Wiki 的 Ring Matron 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Summon two 3/2 Imps.」；
    /// 补丁记录里卡面的最后一条改动是「Patch 19.0.0.65614 (2020-11-12): Added.」（之后只有酒馆战棋的改动）；页面没有备注一节。
    /// 嘲讽在定义标签里。亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，2026-12-14 下载原页读过：「Deathrattles and
    /// death-related effects take place after damage has been exchanged and minions/weapons/locations have been destroyed and removed
    /// from the board.」），所以满场时它腾出的位置正好给一个小鬼，只召唤得下一个：SummonTask 自己按空位数召唤。召唤物落在它死掉的位置
    /// （SummonSide.DEATHRATTLE）。本体还在场上时被触发而场已满，就不召唤：SummonTask 场满时返回 STOP，包一层条件，不挡后面的任务。
    /// </summary>
    internal static class RingMatron
    {
        [LeagueCard("DMF_533", 61884, Version = "6b475bcf39bf")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("DMF_533t", 2, SummonSide.DEATHRATTLE))
            };
        }

        // 火焰小鬼（DMF_533t）：2 费 3/2 的恶魔，白板，没有行为。
        [LeagueCard("DMF_533t", 63273, Version = "dd16836e3850")]
        internal static void ConfigureFieryImp(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
