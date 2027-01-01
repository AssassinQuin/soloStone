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
    internal static partial class Amitut
    {
        [LeagueCard("BE_143t2e", 134801, StandardModule = true)]
        internal static void ConfigureGrant(Card card)
        {
            card.Implemented = true;
            card.RetainedEnchant = true; // 保留附魔声明：无历史模式下也要有附魔实体（LifecycleRules.RetainActor）。
            card.CastWhenDrawnEnchant = true; // 抽到即施法附魔声明：抽牌流与复制状态迁移按这个声明认它。
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.CASTSWHENDRAWN, EffectOperator.SET, 1)) };
        }
    }
}
