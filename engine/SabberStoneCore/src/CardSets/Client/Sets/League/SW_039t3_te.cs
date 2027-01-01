using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    internal static partial class FinalShowdown
    {

        // 衍生附魔（库尔特鲁斯的战吼）：你的手牌费用 -2 的光环。
        [LeagueCard("SW_039t3_te", 67557, Version = "7b950bd5aeb0")]
        internal static void ConfigureKurtrusEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) };
        }
    }
}
