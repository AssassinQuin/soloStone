using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class HealthDrink
    {
        // VAC_951t 与上一张卡共用行为：转发包装，指纹钉 dbb723acddbf。
        [LeagueCard("VAC_951t", 111600, Version = "d118ef91f672")]
        internal static void Configure_VAC951t(Card card) => Configure(card);
    }
}
