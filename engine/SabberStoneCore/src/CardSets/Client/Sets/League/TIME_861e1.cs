using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TimelooperToki
    {
        [LeagueCard("TIME_861e1", 122364, StandardModule = true)]
 internal static void ConfigureTracker(Card card) { card.Implemented = true; card.Power = new Power(); }
    }
}
