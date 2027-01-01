using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class EscapeTheUnderfel
    {

        [LeagueCard("TLC_446t", 118227, StandardModule = true)]
        internal static void Reward(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("TLC_446t1", SummonSide.DEFAULT) };
        }
    }
}
