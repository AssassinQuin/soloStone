using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 亮石旋岩虫（DEEP_024，dbf 102424）：4 费 4/4 的牧师元素随从。卡表文本「吸血。快枪：造成5点伤害。
    /// 锻造：将快枪变为战吼。」英文「Lifesteal Quickdraw: Deal 5 damage. Forge: Change Quickdraw to
    /// Battlecry.」
    /// 规则出处（Hearthstone Wiki 的 Glowstone Gyreworm 页，2026-12-15 下载原页读过）：卡面即全部，补丁
    /// 记录只有 28.4.0.192412（2024-01-18）「Added.」，页面没有备注一节；完整标签 LIFESTEAL=1 QUICKDRAW=1
    /// FORGE=1 FORGES_INTO=102425 DECK_ACTION_COST=2；Wiki tags 有 Targeted——快枪的造成伤害有目标箭头。
    /// 卡表导出没带 LIFESTEAL 的数值（mechanics 里有、tags 里没有），两张都 SetPrintedLifesteal(true)。
    /// 未锻造：快枪时（KeywordRules.Quickdraw——这张牌是这一回合进的手牌且从手里打出）在战吼位造成 5 点
    /// 伤害，目标任意角色（REQ_TARGET_IF_AVAILABLE + SourceTargetingAvailabilityPredicate：只有进手牌是
    /// 这一回合的才有目标箭头——KeywordRules.QuickdrawReplacesTarget 的反向谓词）；不是快枪就只是个 4/4，
    /// 没有目标也没有效果。吸血随 DamageTask 的结算自动走（HealingRules.BeginDamage 问来源）。
    /// 锻造（HandActionRules）：card.ForgeTarget = "DEEP_024t"，在手里花 2 费换成锻造版，不算打出。
    /// 锻造后的亮石旋岩虫（DEEP_024t，dbf 102425）是普通战吼「造成5点伤害」（REQ_TARGET_TO_PLAY，
    /// 任何角色），吸血同——这时快枪不再是条件，哪回合打都发生。
    /// </summary>
    internal static class GlowstoneGyreworm
    {
        internal const int DbfId = 102424;
        internal const int ForgedDbfId = 102425;

        [LeagueCard("DEEP_024", DbfId, Version = "c3ff3171ee2e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPrintedLifesteal(true);
            card.ForgeTarget = "DEEP_024t";
            // 快枪的造成伤害有目标（Wiki tags 的 Targeted）：REQ_TARGET_IF_AVAILABLE——有合法目标就必须选，
            // 没有就照常打出；目标箭头只在快枪的回合有（谓词是 KeywordRules.QuickdrawReplacesTarget 的反向）。
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
            card.SourceTargetingAvailabilityPredicate = source => KeywordRules.EnteredHandThisTurn(source);
            card.Power = new Power { PowerTask = ComplexTask.Conditional(
                new SelfCondition(me => KeywordRules.Quickdraw(me)),
                new DamageTask(5, EntityType.TARGET)) };
        }

        // 锻造后的亮石旋岩虫（DEEP_024t，dbf 102425）：卡表文本「Forged, Lifesteal Battlecry: Deal 5 damage.」
        [LeagueCard("DEEP_024t", ForgedDbfId, Version = "a677eb9b59a7")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPrintedLifesteal(true);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = new DamageTask(5, EntityType.TARGET) };
        }
    }
}
