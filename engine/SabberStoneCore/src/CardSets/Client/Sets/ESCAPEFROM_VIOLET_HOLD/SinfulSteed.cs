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
    internal static class SinfulSteed
    {
        [LeagueCard("CAP_800", 127060, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.RestoresRebornState = true; // 回卷恢复重生声明（Minion.RestoresRebornState 读）。
            card.Power = new Power();
        }
        [LeagueCard("CAP_800e", 134669, StandardModule = true)]
        internal static void ConfigureGrant(Card card)
        {
            card.Implemented = true;
            card.RetainedEnchant = true; // 保留附魔声明：无历史模式下也要有附魔实体（LifecycleRules.RetainActor）。
            card.RestoresRebornState = true; // 回卷恢复重生声明：附魔在场时同样恢复（Minion.RestoresRebornState 读）。
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.REBORN, EffectOperator.SET, 1)) };
        }
    }
}
