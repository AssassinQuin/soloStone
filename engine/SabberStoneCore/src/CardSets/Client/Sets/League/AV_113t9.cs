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

        // ------------------------------------------------------------------ AV_113t9 强化冰霜陷阱

        /// <summary>强化冰霜陷阱（AV_113t9，dbf 71468）：2 费奥秘。「当你的对手施放一个法术时，改为将其移回拥有者的手牌，并且法力值消耗增加（2）点。」
        /// 它在秘密区里的时候同时是卡在这里声明的一张法术反制（Counters；找反制、翻开最早进场的
        /// 那一份都在 Actions/CounterRules）：CAST_SPELL 触发任务先把「回手」标签和 t9e「费用加（2）」挂到被施放的法术上
        /// （事件源作为 target 进任务），随后的反制结算把它记为被反制——不生效、不退费——结算出口按标签把它送回施法者的
        /// 手牌（手牌满了进墓地）。如果对面还有更早挂上的反制，本奥秘按兵不动（读法见文件头），法术被更早的反制反制掉。
        /// </summary>
        [LeagueCard("AV_113t9", 71468, Version = "5faa3b3ef3d1")]
        internal static void ConfigureImprovedIceTrap(Card card)
        {
            card.Implemented = true;
            card.Counters = CardType.SPELL;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new CustomTask(ReturnInstead)
                }
            };
        }
    }
}
