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

        // ------------------------------------------------------------------ AV_113t7 强化集群战术

        /// <summary>强化集群战术（AV_113t7，dbf 70207）：2 费奥秘。「当一个友方随从受到攻击时，召唤两个该随从的3/3的复制。」
        /// 读法见文件头：复制的是被攻击的那只随从（事件里的防御者），两份、各 3/3；复制是另起的实体，召唤前把攻击、
        /// 生命写成 3/3（进战场前带自己的数值，同星舰的发射体）。场面满了就不召唤（召唤任务同款判断）。</summary>
        [LeagueCard("AV_113t7", 70207, Version = "cd14e533d521")]
        internal static void ConfigureImprovedPackTactics(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = OwnerDefenderIs(CardType.MINION),
                    SingleTask = ComplexTask.Secret(new CustomTask(SummonTwoCopies))
                }
            };
        }
    }
}
