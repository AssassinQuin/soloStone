using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 罪奔者（REV_251，dbf 77308）：5 费 6/5 的中立普通随从，野兽和亡灵。卡表文本「亡语：随机消灭一个敌方随从。」
    /// 规则出处（Hearthstone Wiki 的 Sinrunner 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Destroy a random enemy minion.」；
    /// 补丁记录里卡面的最后一条改动是「Patch 25.0.0.158725 (2022-11-29): Minion types are now Beast / Undead (previously: Beast).」；页面没有备注一节。
    /// 「一个敌方随从」是敌方随从里随机挑一个（RandomTask 取 OP_MINIONS），再消灭它（DestroyTask 标记待消灭，死亡结算时一起结算）。
    /// 没有候选时 RandomTask 返回 STOP，链到这里为止；链（StateTaskList）不把 STOP 往外传，亡语照常结束。
    /// </summary>
    internal static class Sinrunner
    {
        [LeagueCard("REV_251", 77308, Version = "d458531331c4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.OP_MINIONS),
                    new DestroyTask(EntityType.STACK))
            };
        }
    }
}
