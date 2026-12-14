using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 强音雷象（ETC_086，dbf 91076）：10 费 6/12 的中立普通随从，野兽。卡表文本「嘲讽。亡语：对所有敌方随从造成3点伤害。」
    /// 规则出处（Hearthstone Wiki 的 Amplified Elekk 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Deal 3 damage to all enemy
    /// minions.」；补丁记录里卡面的最后一条改动是「Patch 26.0.0.170824 (2023-04-04): Added.」；页面没有备注一节。
    /// 嘲讽在定义标签里。亡语对每个敌方随从打 3 点，不打英雄、不打己方随从；随从的效果不是法术，不吃法强。敌方没有随从时没有对象，空转。
    /// </summary>
    internal static class AmplifiedElekk
    {
        [LeagueCard("ETC_086", 91076, Version = "578193806172")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = new DamageTask(3, EntityType.OP_MINIONS) };
        }
    }
}
