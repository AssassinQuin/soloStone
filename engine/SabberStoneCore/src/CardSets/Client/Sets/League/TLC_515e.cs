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
    internal static partial class CultistMap
    {
        [LeagueCard("TLC_515e", 121756, StandardModule = true)]
        internal static void ConfigureWatch(Card card) => ConfigureMapWatch(card, fromDeck: true, endsOnDormant: false);
    }
}
