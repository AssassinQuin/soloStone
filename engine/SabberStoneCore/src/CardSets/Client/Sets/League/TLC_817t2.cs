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
        [LeagueCard("TLC_817t2", 119726, StandardModule = true)]
        internal static void Shadow(Card card) => Component(card, 6, "TLC_817t4");
    }
}
