using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 巨型猫头鹰（AV_704，dbf 67927）：7 费 8/4 的中立普通随从，野兽。卡表文本「亡语：随机对一个敌人造成8点伤害。」
    /// 规则出处（Hearthstone Wiki 的 Humongous Owl 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Deal 8 damage to a random enemy.」；
    /// 补丁记录里卡面的最后一条改动是「Patch 22.0.0.126807 (2021-11-30): Added.」；页面没有备注一节。
    /// 「一个敌人」是敌方的英雄和随从里随机挑一个（RandomTask 取 ENEMIES），再对它打 8 点。没有候选时 RandomTask 返回 STOP，
    /// 链到这里为止；链（StateTaskList）不把 STOP 往外传，亡语照常结束。
    /// </summary>
    internal static class HumongousOwl
    {
        [LeagueCard("AV_704", 67927, Version = "e9277f9bbf1a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.ENEMIES),
                    new DamageTask(8, EntityType.STACK))
            };
        }
    }
}
