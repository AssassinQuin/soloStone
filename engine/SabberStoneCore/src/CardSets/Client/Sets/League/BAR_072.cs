using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 火刃侍僧（BAR_072，dbf 62581）：5 费 1/1 的中立稀有随从。卡表文本「亡语：召唤一个5/8并具有嘲讽的恶魔生物。」
    /// 规则出处（Hearthstone Wiki 的 Burning Blade Acolyte 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Summon a 5/8 Demonspawn
    /// with Taunt.」；补丁记录里卡面的最后一条改动是「Patch 20.0.0.77662 (2021-03-25): Added.」；页面没有备注一节。
    /// 亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，2026-12-14 下载原页读过：「Deathrattles and death-related effects
    /// take place after damage has been exchanged and minions/weapons/locations have been destroyed and removed from the board.」），
    /// 所以满场时它腾出的位置正好给召唤物；召唤物落在它死掉的位置（SummonSide.DEATHRATTLE）。本体还在场上时被触发而场已满，
    /// 就不召唤：SummonTask 场满时返回 STOP，包一层条件，不挡后面的任务。
    /// </summary>
    internal static class BurningBladeAcolyte
    {
        [LeagueCard("BAR_072", 62581, Version = "992352c62f09")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("BAR_072t", SummonSide.DEATHRATTLE))
            };
        }

        // 恶魔生物（BAR_072t）：6 费 5/8 的恶魔，嘲讽在定义里，没有行为。
        [LeagueCard("BAR_072t", 62589, Version = "7024924b45cf")]
        internal static void ConfigureDemonspawn(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
