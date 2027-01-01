using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class BloodthistleIllusionist
    {
        [LeagueCard("EDR_780e1", 117301, StandardModule = true)]
        internal static void Ambiguous(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
