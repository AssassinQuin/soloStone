using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Daze
    {

        [LeagueCard("CATA_215e", 123378, StandardModule = true)]
        internal static void ConfigureLock(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = PlayLockRules.Expiry() };
        }
    }
}
