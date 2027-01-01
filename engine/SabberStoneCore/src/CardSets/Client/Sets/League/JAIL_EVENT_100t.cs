using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Watfin
    {
        [LeagueCard("JAIL_EVENT_100t", 133446, StandardModule = true)] internal static void Token(Card c) {
            c.Implemented = true; Cards.DeclareLegacyPoolExclusion(c);
            DiscoverRealRules.DeclareMaskedOffer(c);
        }
    }
}
