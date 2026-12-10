using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 心灵按摩师（VAC_512）：「每当本随从受到伤害，也对该数量的你的英雄造成伤害。」
    /// 受伤触发（TAKE_DAMAGE，TriggerSource.SELF，上游托尔托拉 EDR_471 同一个写法），
    /// 伤害量从触发事件里读（EventNumber），等量打在自己的英雄上（0 点伤不触发）。
    /// </summary>
    internal static class BrainMasseuse
    {
        internal const int DbfId = 105815;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE) {
                TriggerSource = TriggerSource.SELF,
                Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 0),
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int amount = g.CurrentEventData.EventNumber;
                    if (amount > 0 && s is Character victim)
                        victim.Controller.Hero.TakeDamage((IPlayable)s, amount);
                })
            } };
        }
    }
}
