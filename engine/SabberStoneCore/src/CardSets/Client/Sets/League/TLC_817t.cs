using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ReachEquilibrium
    {

        [LeagueCard("TLC_817t", 117545, StandardModule = true)]
        internal static void Holy(Card card) => Component(card, 5, "TLC_817t3");
    }
}
