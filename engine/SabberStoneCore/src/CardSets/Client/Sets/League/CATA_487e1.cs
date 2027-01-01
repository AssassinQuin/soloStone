using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Raincaller
    {
        [LeagueCard("CATA_487e1", 131270, StandardModule = true)]
        internal static void ConfigureLock(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
