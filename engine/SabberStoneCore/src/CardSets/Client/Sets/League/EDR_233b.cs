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
        [LeagueCard("EDR_233b", 114371, StandardModule = true)]
        internal static void ConfigureFalcons(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("EDR_233t2",2) };
        }
    }
}
