using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MorbidSwarm
    {
        [LeagueCard("EDR_813at", 117526, StandardModule = true)]
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
