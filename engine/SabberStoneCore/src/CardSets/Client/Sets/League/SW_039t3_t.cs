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

        // 衍生随从屠魔者库尔特鲁斯（SW_039t3_t）：战吼把 SW_039t3_te 挂给玩家（本局的剩余时间内）。
        [LeagueCard("SW_039t3_t", 67541, Version = "3a1bca15671b")]
        internal static void ConfigureKurtrus(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask(KurtrusEnchantId, EntityType.CONTROLLER) };
        }
    }
}
