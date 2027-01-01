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

        // 流水祈咒（AV_258p2，dbf 70520）：「为所有友方角色恢复#6点生命值。每回合切换。」友方角色是英雄加随从
        // （IncludeTask 的 FRIENDS）。
        [LeagueCard("AV_258p2", 70520, Version = "194fe5c1fab3")]
        internal static void ConfigureWater(Card card) => Invocation(card, new HealTask(6, EntityType.FRIENDS));
    }
}
