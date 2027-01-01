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
    internal static partial class MountainMap
    {
        [LeagueCard("TLC_464e", 118226, StandardModule = true)]
        internal static void ConfigureWatch(Card card) => CultistMap.ConfigureMapWatch(card, fromDeck: false, endsOnDormant: true);
    }
}
