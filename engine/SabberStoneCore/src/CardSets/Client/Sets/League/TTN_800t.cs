using System;
using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class GolgannethTheThunderer
    {

        // 狂海怒涛（TTN_800t，dbf 96911）：「对所有敌人造成 3 点伤害，并使所有友方角色恢复 6 点生命值。」
        // 以高戈奈斯自己为伤害来源（麦芽岩浆的写法）：不受法术伤害加成，受他自己的生命偷取、剧毒影响，
        // 用了就揭潜行（三条都在 TitanRules.Use / Character.TakeDamage 里按随从来源结算）。
        [LeagueCard("TTN_800t", 96911, Version = "d832a07b656b")]
        internal static void ConfigureOceans(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DamageTask(3, EntityType.ENEMIES),
                new HealTask(6, EntityType.FRIENDS)) };
        }
    }
}
