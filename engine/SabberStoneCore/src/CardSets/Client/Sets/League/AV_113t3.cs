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

        // ------------------------------------------------------------------ AV_113t3 强化毒蛇陷阱

        /// <summary>强化毒蛇陷阱（AV_113t3，dbf 67808）：2 费奥秘。「当你的随从受到攻击时，召唤三条2/2的蛇。」
        /// 触发照上游毒蛇陷阱 EX1_554（ATTACK、防御者是己方随从、召唤三条蛇），蛇从 1/1 的 EX1_554t 换成 2/2 的
        /// AV_113t3t2；防御者同样加「是这份奥秘的主人的随从」的判断。</summary>
        [LeagueCard("AV_113t3", 67808, Version = "09f1d52dbcfa")]
        internal static void ConfigureImprovedSnakeTrap(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = OwnerDefenderIs(CardType.MINION),
                    SingleTask = ComplexTask.Secret(new SummonTask("AV_113t3t2", 3))
                }
            };
        }
    }
}
