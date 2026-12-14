using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 石裔干将（REV_375，dbf 79532）：10 费 8/8 的中立普通随从。卡表文本「突袭，亡语：召唤一只8/8并具有突袭的墓翼蝠。」
    /// 规则出处（Hearthstone Wiki 的 Stoneborn General 页，2026-12-14 下载原页读过）：卡面「Rush Deathrattle: Summon an 8/8 Gravewing
    /// with Rush.」；补丁记录里卡面的最后一条改动是「Patch 24.0.0.145077 (2022-07-26): Added.」（之后只有金色版的获取方式变了）；页面没有备注一节。
    /// 突袭在定义标签里。亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，2026-12-14 下载原页读过：「Deathrattles and
    /// death-related effects take place after damage has been exchanged and minions/weapons/locations have been destroyed and removed
    /// from the board.」），所以满场时它腾出的位置正好给召唤物；召唤物落在它死掉的位置（SummonSide.DEATHRATTLE）。本体还在场上时被触发
    /// 而场已满，就不召唤：SummonTask 场满时返回 STOP，包一层条件，不挡后面的任务。
    /// </summary>
    internal static class StonebornGeneral
    {
        [LeagueCard("REV_375", 79532, Version = "d7693078b3a1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("REV_375t", SummonSide.DEATHRATTLE))
            };
        }

        // 墓翼蝠（REV_375t）：8 费 8/8，突袭在定义里，没有行为。
        [LeagueCard("REV_375t", 79533, Version = "b51b85130ed2")]
        internal static void ConfigureGravewing(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
