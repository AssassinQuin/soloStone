using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 空军指挥官穆维里克（AV_293，dbf 70292）：4 费 2/5 的德鲁伊传说随从，突袭。卡表文本「突袭。你的随从拥有
    /// "荣誉消灭：召唤一只2/2并具有突袭的双足飞龙。"」。
    /// 规则出处（Hearthstone Wiki 的 Wing Commander Mulverick 页与 Silence 页，2026-12-20 下载原页读过）：
    /// Mulverick 页的备注就是授予句原文，没有额外裁定；Silence 页三条与此处相关——「Ongoing effects
    /// continuously provided by another card」不在沉默摘掉的单子上、「Silencing a target will only remove
    /// currently active effects.」（被授予的随从被沉默，光环按次重挂回来）、「However, ongoing effects can be
    /// removed by silencing a minion that is generating the effect.」（沉默穆维里克本身才断授予）。
    /// <para>授予的引擎钩子（E34，实体级光荣杀授予）：任务在 <see cref="HonorableKillRules.DeclareGrant"/>
    /// 声明、伤害结算处 <see cref="HonorableKillRules.TaskOf"/> 问到；关键词标签由这条光环挂——AV_293e 的
    /// Enchant 只做 HONORABLE_KILL 标签，穆维里克离场或被沉默光环散、标签跟着走，被授予者被沉默光环重挂
    ///（wiki 的裁定）。突袭在卡表行里（791），不补。</para>
    /// </summary>
    internal static partial class WingCommanderMulverick
    {
        internal const string Id = "AV_293";
        internal const string Grant = "AV_293e";
        internal const string Wyvern = "AV_293t";

        [LeagueCard("AV_293", 70292, Version = "44e6aaacaa05")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                // 「你的随从拥有」：光环把 AV_293e 的标签挂在每个友方随从上（含他自己），进出场、沉默都由
                // 光环更新统一管（SC_000te 的同一条路）。
                Aura = new Aura(AuraType.BOARD, Grant),
            };
            // 授予的任务（E34）：这里只声明，判定和入队在 Actions/HonorableKillRules；AV_293e 的 Enchant
            // 只做 HONORABLE_KILL 标签（ConfigureGrant）。
            HonorableKillRules.DeclareGrant(card, new SummonTask(Wyvern));
        }
    }
}
