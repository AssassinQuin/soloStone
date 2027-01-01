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
    internal static partial class ResilientSavior
    {
        [LeagueCard("MEND_801e", 123628, StandardModule = true)]
        internal static void ConfigureLedger(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
