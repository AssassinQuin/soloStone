using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SleetSkater
    {

        // 微型滑冰元素（TOY_375t）：1 费 1/1，同一个战吼。
        [LeagueCard("TOY_375t", 103349, Version = "081fce245ba3")]
        internal static void ConfigureMini(Card card)
        {
            card.Implemented = true;
            ConfigureSkater(card);
        }
    }
}
