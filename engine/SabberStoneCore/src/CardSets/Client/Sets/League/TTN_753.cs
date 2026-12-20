using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鼓动火焰（TTN_753，dbf 98565）：3 费的战士普通法术，火焰派系。
    /// 「对一个随从造成$5点伤害。锻造：然后造成$5点伤害，随机分配到所有敌方随从身上。」
    /// 规则出处（Hearthstone Wiki 的 Bellowing Flames 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现。目标只能指定随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET，照矮人流星 DMF_057）；
    /// $5 是法术伤害位（DamageTask 结算时加法术伤害）。锻造是手牌动作（Actions/HandActionRules）：
    /// card.ForgeTarget = "TTN_753t"，在手里花 2 费换成锻造版，不算打出。
    /// 锻造后的鼓动火焰（TTN_753t，dbf 98566）：目标同上，先打那个随从 $5，再照奥术飞弹一族
    /// （玩具故障 MIS_107 的写法）SplitHits.Inline 发 $5（含法术伤害，结算时读一遍）枚、每枚
    /// ComplexTask.DamageRandomTargets 打一个随机存活敌方随从 1 点（死亡结算留在技能序列之外，
    /// deathProcessing: false，死了的不再中弹）；只分给敌方随从，英雄不在内；场上没有敌方随从就什么都不打。
    /// </summary>
    internal static class BellowingFlames
    {
        internal const int DbfId = 98565;
        internal const int ForgedDbfId = 98566;
        private const string ForgedId = "TTN_753t";

        [LeagueCard("TTN_753", DbfId, Version = "7112233e2afd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.ForgeTarget = ForgedId;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new DamageTask(5, EntityType.TARGET) };
        }

        // 锻造后的鼓动火焰（TTN_753t，dbf 98566）：「Forged. Deal $5 damage to a minion, then deal
        // $5 damage split among all enemy minions.」目标同卡面，两段各自吃当时的法术伤害。
        [LeagueCard(ForgedId, ForgedDbfId, Version = "db4fde438e39")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DamageTask(5, EntityType.TARGET),
                Blast) };
        }

        // 第二段：$5（含法术伤害）随机分配到所有敌方随从身上，照 MIS_107 的分摊小块。
        private static readonly ISimpleTask Blast = new CustomTask((g, c, s, t, k) => {
            int amount = SpellDamageRules.Amount((IPlayable)s, 5);
            SplitHits.Inline(g, c, s, amount, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1),
                deathProcessing: false);
        });
    }
}
