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
    internal static partial class SinfulSteed
    {
        [LeagueCard("CAP_800", 127060, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.RestoresRebornState = true; // 回卷恢复重生声明（Minion.RestoresRebornState 读）。
            card.Power = new Power();
        }
    }
}
