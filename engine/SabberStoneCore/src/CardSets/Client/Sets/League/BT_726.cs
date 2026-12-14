using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 龙喉巡天者（BT_726，dbf 57186）：6 费 5/6 的中立普通随从，龙。卡表文本「亡语：召唤一个3/4的龙骑士。」
    /// 规则出处（Hearthstone Wiki 的 Dragonmaw Sky Stalker 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Summon a 3/4 Dragonrider.」；
    /// 补丁记录里卡面的最后一条改动是「Patch 17.0.0.44222 (2020-03-26): Added.」；页面没有备注一节。
    /// 亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，2026-12-14 下载原页读过：「Deathrattles and death-related effects
    /// take place after damage has been exchanged and minions/weapons/locations have been destroyed and removed from the board.」），
    /// 所以满场时它腾出的位置正好给召唤物；召唤物落在它死掉的位置（SummonSide.DEATHRATTLE）。本体还在场上时被触发而场已满，
    /// 就不召唤：SummonTask 场满时返回 STOP，包一层条件，不挡后面的任务。
    /// </summary>
    internal static class DragonmawSkyStalker
    {
        [LeagueCard("BT_726", 57186, Version = "44bca594d39d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("BT_726t", SummonSide.DEATHRATTLE))
            };
        }

        // 龙骑士（BT_726t）：3 费 3/4，白板，没有行为。
        [LeagueCard("BT_726t", 57200, Version = "bde468feb0c9")]
        internal static void ConfigureDragonrider(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
