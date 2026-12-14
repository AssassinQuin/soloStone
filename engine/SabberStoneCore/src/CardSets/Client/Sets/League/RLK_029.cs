using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 裂肤石像鬼（RLK_029，dbf 78329）：6 费 4/6 的中立普通随从，亡灵。卡表文本「嘲讽，亡语：随机对一个敌人造成4点伤害。」
    /// 规则出处（Hearthstone Wiki 的 Shatterskin Gargoyle 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Deal 4 damage to a random
    /// enemy.」；补丁记录里卡面的最后一条改动是「Patch 25.0.0.158725 (2022-11-29): Added.」（之后只有画师变了）；页面没有备注一节。
    /// 嘲讽在定义标签里。「一个敌人」是敌方的英雄和随从里随机挑一个（RandomTask 取 ENEMIES），再对它打 4 点。没有候选时 RandomTask
    /// 返回 STOP，链到这里为止；链（StateTaskList）不把 STOP 往外传，亡语照常结束。
    /// </summary>
    internal static class ShatterskinGargoyle
    {
        [LeagueCard("RLK_029", 78329, Version = "d15f0c81caa9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.ENEMIES),
                    new DamageTask(4, EntityType.STACK))
            };
        }
    }
}
