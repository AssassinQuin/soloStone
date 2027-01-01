using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BeaststalkerTavish
    {

        // ------------------------------------------------------------------ AV_113t2 强化冰冻陷阱

        /// <summary>强化冰冻陷阱（AV_113t2，dbf 67805）：2 费奥秘。「当一个敌方随从攻击时，将其移回拥有者的手牌，并且法力值消耗增加（4）点。」
        /// 触发和结算照上游冰冻陷阱 EX1_611（ATTACK、攻击者是敌随从、退回攻击者的手牌、退回后挂费用），
        /// 费用从 +(2) 改为 +(4)，费用挂定义行里就有的附魔 AV_113t2e。攻击被退回的随从打断（引擎的攻击proposal作废）。</summary>
        [LeagueCard("AV_113t2", 67805, Version = "0a9a3c6c5c83")]
        internal static void ConfigureImprovedFreezingTrap(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.TARGET, SelfCondition.IsNotDead),
                        new FlagTask(true, ComplexTask.Secret(
                            new ReturnHandTask(EntityType.TARGET),
                            new AddEnchantmentTask("AV_113t2e", EntityType.TARGET))))
                }
            };
        }
    }
}
