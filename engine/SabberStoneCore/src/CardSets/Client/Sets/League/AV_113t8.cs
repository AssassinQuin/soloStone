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

        // ------------------------------------------------------------------ AV_113t8 强化打开兽笼

        /// <summary>强化打开兽笼（AV_113t8，dbf 70208）：2 费奥秘。「当你的回合开始时，如果你控制着两个随从，
        /// 召唤两个动物伙伴。」回合开始的触发照原版打开兽笼的句子（TURN_START，只在自己的回合开始发，引擎对
        /// 奥秘的回合开始触发不按「当回合施放」挡）；「两只」的判断按「至少两只」读（读法见文件头），条件不满足
        /// 奥秘不翻开、留着。伙伴同召唤宠物。</summary>
        [LeagueCard("AV_113t8", 70208, Version = "077ab6543cd5")]
        internal static void ConfigureImprovedOpenTheCages(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    Condition = new SelfCondition(owner => owner.Controller.BoardZone.Count >= 2),
                    SingleTask = ComplexTask.Secret(new CustomTask((game, controller, source, target, stack)
                        => SummonCompanions(game, controller, source, 2)))
                }
            };
        }
    }
}
