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

        // ------------------------------------------------------------------ AV_113t1 强化爆炸陷阱

        /// <summary>强化爆炸陷阱（AV_113t1，dbf 67804）：2 费奥秘。「当你的英雄受到攻击，对所有敌人造成$3点伤害。」
        /// 触发和结算照上游爆炸陷阱 EX1_610（ATTACK、防御者是己方英雄、对所有敌人造成伤害），伤害按强化版是 3；
        /// 防御者再加一道「是这份奥秘的主人的英雄」的判断，自己的进攻不点亮它。</summary>
        [LeagueCard("AV_113t1", 67804, Version = "ce7bc2e424d7")]
        internal static void ConfigureImprovedExplosiveTrap(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = OwnerDefenderIs(CardType.HERO),
                    SingleTask = ComplexTask.Secret(new DamageTask(3, EntityType.ENEMIES, true))
                }
            };
        }
    }
}
