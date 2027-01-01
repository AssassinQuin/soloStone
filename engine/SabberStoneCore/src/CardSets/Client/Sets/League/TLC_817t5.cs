using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Soletos
    {
        [LeagueCard("TLC_817t5", 119879, StandardModule = true)]
        internal static void Cycle(Card card) => Configure(card, true, true);
    }
}
