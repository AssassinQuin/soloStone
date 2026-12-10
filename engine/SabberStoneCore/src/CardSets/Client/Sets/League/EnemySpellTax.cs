using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「下个回合敌方法术的费用增加 N 点」的共用办法（异教低阶牧师 SCH_713 是 1、音箱践踏者 JAM_034 是 2）。
    /// 税是一张挂在对手身上的费用附魔：OP_HAND 光环、只看法术、对手回合结束时撤掉
    /// （CORE 异教低阶牧师的税附魔 SCH_713e 就是这么配的，见 Sets/CORE/NeutralA/CultNeophyte.cs）。
    /// 附魔定义带着一张回合的标签（362），引擎会把这类实例记进一回合效果清单、回合结束统一撤掉；
    /// 这里照 CORE 的写法把它从那份清单里拿出来，光环自己挂，自己的 RemoveTrigger 负责过期。
    /// </summary>
    internal static class EnemySpellTax
    {
        /// <summary>配置税附魔的定义（每个税额一张附魔卡）。</summary>
        internal static void ConfigureTax(Card card, int amount)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(amount)) {
                Condition = SelfCondition.IsSpell,
                RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn) } };
        }

        /// <summary>战吼结算：给对手挂上 taxId 这张税附魔。</summary>
        internal static void Apply(Game game, Controller controller, IPlayable source, string taxId)
        {
            var tax = Cards.FromId(taxId);
            var enchantment = Enchantment.GetInstance(controller, source, controller.Opponent, tax);
            game.OneTurnEffectEnchantments.Remove(enchantment);
            tax.Power.Aura.Activate(enchantment);
        }
    }
}
