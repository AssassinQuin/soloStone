using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Soletos
    {
        [LeagueCard("TLC_817t4", 118552, StandardModule = true)]
        internal static void Death(Card card) => Configure(card, false, true);
    }
}
