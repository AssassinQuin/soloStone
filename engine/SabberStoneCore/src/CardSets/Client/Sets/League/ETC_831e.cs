using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ThornmantleMusician
    {

        // 刺鬃缪斯（ETC_831e）：挂在英雄上，你召唤的下一只野兽获得+1/+1。
        // 触发器的 Condition 拿到的是事件源（被召唤的随从）；触发器任务里的目标是那一只。
        [LeagueCard("ETC_831e", 91501, Version = "9a4f57b0654e")]
        internal static void ConfigureMuse(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(source => source is Minion summoned && summoned.IsRace(Race.BEAST)),
                    RemoveAfterTriggered = true,
                    SingleTask = new ApplyEffectTask(EntityType.TARGET, Effects.Attack_N(1), Effects.Health_N(1))
                }
            };
        }
    }
}
