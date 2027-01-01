using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GraceOfTheGreatwolf
    {
        [LeagueCard("EDR_263", 115058, StandardModule = true)]
        internal static void Configure(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
