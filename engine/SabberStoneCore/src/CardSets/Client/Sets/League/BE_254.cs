using System;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Isiset
    {
        [LeagueCard("BE_254", 129790, StandardModule = true)]
        internal static void ConfigureConstruct(Card card)
 { card.Implemented = true; }
    }
}
