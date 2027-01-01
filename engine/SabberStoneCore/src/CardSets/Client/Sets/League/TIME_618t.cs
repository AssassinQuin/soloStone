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
    internal static partial class HuskEternalReaper
    {
        [LeagueCard("TIME_618t", 123094, StandardModule = true)]
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
