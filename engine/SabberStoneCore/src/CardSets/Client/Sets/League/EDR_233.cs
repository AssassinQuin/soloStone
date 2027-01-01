using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class SpiritsOfTheForest
    {
        [LeagueCard("EDR_233", 114369, StandardModule = true)]
        internal static void Configure(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
