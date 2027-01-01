using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RenferalTheMalignant
    {

        [LeagueCard("EDR_526e", 120480, StandardModule = true)]
        internal static void ConfigureLock(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = PlayLockRules.Expiry() };
        }
    }
}
