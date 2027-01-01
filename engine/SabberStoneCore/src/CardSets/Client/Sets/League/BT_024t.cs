using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LibramOfHope
    {

        // 远古守卫（BT_024t，dbf 57471）：8 费 8/8 的随从，嘲讽和圣盾在定义标签里，白板，没有行为。
        [LeagueCard("BT_024t", 57471, Version = "c30e598e45f5")]
        internal static void ConfigureGuardian(Card card)
        {
            card.Implemented = true;
        }
    }
}
