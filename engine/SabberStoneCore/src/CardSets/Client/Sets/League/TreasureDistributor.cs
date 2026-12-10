using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 宝藏经销商（TOY_518）：「在你召唤一个海盗后，使其获得+1攻击力。」
    /// AFTER_SUMMON 在打出的随从（打出结算的收尾里也发一次）和效果召唤的随从（SummonBlock 的收尾）
    /// 身上都会发；召唤它自己的那次不触发（Trigger 的校验排除自己）。
    /// </summary>
    internal static class TreasureDistributor
    {
        internal const int DbfId = 103548;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = SelfCondition.IsRace(Race.PIRATE),
                SingleTask = new AddEnchantmentTask("TOY_518e", EntityType.TARGET) } };
        }

        // 均分报酬（TOY_518e）：+1 攻击。
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
        }
    }
}
