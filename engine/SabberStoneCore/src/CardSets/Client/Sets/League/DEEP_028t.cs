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
    internal static partial class CrystalCluster
    {
        [LeagueCard("DEEP_028t", 102433, StandardModule = true)]
        internal static void Elemental(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
