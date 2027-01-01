using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class ResilientSavior
    {
        [LeagueCard("MEND_801", 123621, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.LOSE_DIVINE_SHIELD) {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new CustomTask((g,c,s,t,stack) => {
                    if (s is Minion minion && !minion.IsSilenced) LifecycleRules.StrengthenRecruits(minion);
                })
            } };
        }
        [LeagueCard("MEND_801e", 123628, StandardModule = true)]
        internal static void ConfigureLedger(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
        [LeagueCard("MEND_801e2", 123630, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.RetainedEnchant = true; // 保留附魔声明：无历史模式下也要有附魔实体（LifecycleRules.RetainActor）。
            card.Power = new Power { Enchant = new Enchant(Effects.Health_N(1)) };
        }
    }
}
