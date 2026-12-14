using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 邪鬼皇后（TOY_914，dbf 104854）：8 费 4/4 的术士普通随从，恶魔。卡表文本「嘲讽，亡语：召唤两个4/6并具有嘲讽的骑士。」
    /// 规则出处（Hearthstone Wiki 的 Wretched Queen 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Summon two 4/6 Knights
    /// with Taunt.」；补丁记录里卡面的最后一条改动是「Patch 29.0.0.195635 (2024-03-11): Added.」；页面没有备注一节。
    /// 嘲讽在定义标签里。亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，2026-12-14 下载原页读过：「Deathrattles and
    /// death-related effects take place after damage has been exchanged and minions/weapons/locations have been destroyed and removed
    /// from the board.」），所以满场时它腾出的位置正好给一个骑士，只召唤得下一个：SummonTask 自己按空位数召唤。召唤物落在它死掉的位置
    /// （SummonSide.DEATHRATTLE）。本体还在场上时被触发而场已满，就不召唤：SummonTask 场满时返回 STOP，包一层条件，不挡后面的任务。
    /// </summary>
    internal static class WretchedQueen
    {
        [LeagueCard("TOY_914", 104854, Version = "ca5d33707c92")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("TOY_914t", 2, SummonSide.DEATHRATTLE))
            };
        }

        // 卑劣骑士（TOY_914t）：5 费 4/6 的恶魔，嘲讽在定义里，没有行为。
        [LeagueCard("TOY_914t", 106281, Version = "fac32185337b")]
        internal static void ConfigureIgnobleKnight(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
