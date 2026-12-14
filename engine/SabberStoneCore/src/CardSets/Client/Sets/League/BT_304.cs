using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 改进型恐惧魔王（BT_304，dbf 56516）：8 费 5/7 的稀有随从，恶魔；卡表里是恶魔猎手和术士的双职业牌，联赛行里职业记的是术士。
    /// 卡表文本「嘲讽，亡语：召唤一个5/5并具有吸血的恐惧魔王。」
    /// 规则出处（Hearthstone Wiki 的 Enhanced Dreadlord 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Summon a 5/5 Dreadlord
    /// with Lifesteal.」；补丁记录里卡面的最后一条改动是「Patch 17.0.0.44222 (2020-03-26): Added.」；页面没有备注一节。
    /// 嘲讽在定义标签里。亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，2026-12-14 下载原页读过：「Deathrattles and
    /// death-related effects take place after damage has been exchanged and minions/weapons/locations have been destroyed and removed
    /// from the board.」），所以满场时它腾出的位置正好给召唤物；召唤物落在它死掉的位置（SummonSide.DEATHRATTLE）。本体还在场上时被触发
    /// 而场已满，就不召唤：SummonTask 场满时返回 STOP，包一层条件，不挡后面的任务。
    /// </summary>
    internal static class EnhancedDreadlord
    {
        [LeagueCard("BT_304", 56516, Version = "edd315a0353b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("BT_304t", SummonSide.DEATHRATTLE))
            };
        }

        // 绝望的恐惧魔王（BT_304t）：5 费 5/5 的恶魔，吸血在定义里，没有行为。
        [LeagueCard("BT_304t", 57702, Version = "c8c95c1abdce")]
        internal static void ConfigureDesperateDreadlord(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
