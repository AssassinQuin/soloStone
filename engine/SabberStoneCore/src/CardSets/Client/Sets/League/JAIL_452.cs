using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DisguisedDetective
    {
        [LeagueCard("JAIL_452", 126627, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Overload = 2;
            card.Power = new Power();
        }
    }
}
