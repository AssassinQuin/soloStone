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
        // VAC_951t2 与上一张卡共用行为：转发包装，指纹钉 386fbb6919f6。
        [LeagueCard("VAC_951t2", 111601, Version = "9917e08019e7")]
        internal static void Configure_VAC951t2(Card card) => Configure(card);
    }
}
