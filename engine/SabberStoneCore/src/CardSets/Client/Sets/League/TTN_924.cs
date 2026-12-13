using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 锋鳞（TTN_924，dbf 97352）：3 费 2/4 的中立史诗龙。卡表文本「卡牌的法力值消耗不能低于（2）点。」
    /// 规则出处（Hearthstone Wiki 的 Razorscale 页和 Cost 页、官方论坛的蓝贴，2026-12-13 下载原页读过）：卡面「Cards can't cost
    /// less than (2).」；页面备注「Razorscale's enchantment is a unique one, where it does not follow the usual card effect priority
    /// rules of: Change own property &gt; Change other cards' properties constantly &gt; Change other cards' properties in a single
    /// instance.」「Razorscale falls into the second group, which means cards like Eye Beam that reference their own properties should
    /// take priority over it. However, Razorscale in this instance takes priority to never let any card cost less than 2.」
    /// 版本：页面补丁记录「Patch 27.0.0.181554 (2023-07-25): Added.」「Patch 27.2.0.183876 (2023-08-22): Fixed a bug where cards
    /// that reduce their own Cost were able to cost less than 2 when Razorscale was in play.」——27.2.0 之后自己减费用的牌也不能低于 2。
    /// 所以它不走蓝贴「Patch 22.0 Card Effect Priority Update」的三类优先级，是一个下限：谁都不能把牌降到 2 以下。
    /// 「下限」是引擎费用管理器里和「上限」对称的运算符（EffectOperator.FLOOR），在双方手牌上挂一个光环；下限怎么夹、出处在哪，
    /// 见 Actions/CostRules.AtLeast（Cost 页：0 的下限在所有修正之后才夹，隐藏费用保留；下限照它）。
    /// 近似：只挂在双方手牌里的牌上——卡面说的是「卡牌」，英雄技能和牌库里的牌不挂；锋鳞被沉默光环就撤了（引擎里光环的常规走法）。
    /// </summary>
    internal static class Razorscale
    {
        [LeagueCard("TTN_924", 97352, Version = "59ab3078ce0d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new Aura(AuraType.HANDS, new Effect(GameTag.COST, EffectOperator.FLOOR, 2)) };
        }
    }
}
