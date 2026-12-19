using System.Collections.Generic;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 刃缚精锐（TOY_913t3，dbf 103176）：5 费 7/4 的恶魔猎手随从，初版印刷，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Glaivebound Adept 页，2026-12-19 下载原页读过）：卡面
    /// 「&lt;b&gt;Battlecry:&lt;/b&gt; If your hero attacked this turn, deal 4 damage.」；补丁记录
    /// 「Patch 17.0.0.44222 (2020-03-26): Added.」「Patch 17.0.2.45932 (2020-04-20): Now has 6 attack
    /// (Down from 7).」——7 点攻击是初版值，现代印制版 BT_495 是 6/4。
    /// 「你的英雄本回合攻击过」读英雄自己的 NumAttacksThisTurn（引擎在提交攻击的两处写它、回合开始清零，
    /// 没造成伤害的攻击也算——Actions/GameCountersRules 的同一口径）。战吼目标：wiki 标签 Targeted，
    /// 任意角色都可以是这一下的目标（「deal 4 damage」的同类战吼同型）。
    /// 目标只在条件成立时给出：Card.TargetingAvailabilityPredicate 配 REQ_TARGET_IF_AVAILABLE——条件不满足时
    /// 这张牌按无目标打出、什么都不做（KeywordRules.ManathirstTarget 同一条路，引擎那条注释写明：
    /// 「渴求没满足时没有目标，满足时和普通的可选目标一样」）。伤害 4 点是随从战吼，不吃法术伤害。
    /// </summary>
    internal static class GlaiveboundAdept
    {
        internal const int DbfId = 103176;

        [LeagueCard("TOY_913t3", DbfId, Version = "4afbdfa4d146")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
            card.TargetingAvailabilityPredicate = (c, _) => c.Hero.NumAttacksThisTurn > 0;
            card.Power = new Power
            {
                PowerTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller.Hero.NumAttacksThisTurn > 0),
                    new DamageTask(4, EntityType.TARGET))
            };
        }
    }
}
