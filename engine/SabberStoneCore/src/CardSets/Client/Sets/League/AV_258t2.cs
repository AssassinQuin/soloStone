using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BrukanOfTheElements
    {

        // 流水祈咒的法术衍生牌（AV_258t2，dbf 67816）：0 费法术，「为所有友方角色恢复6点生命值。」
        [LeagueCard("AV_258t2", 67816, Version = "ce1c08121835")]
        internal static void ConfigureWaterSpell(Card card) => Spell(card, new HealTask(6, EntityType.FRIENDS));
    }
}
