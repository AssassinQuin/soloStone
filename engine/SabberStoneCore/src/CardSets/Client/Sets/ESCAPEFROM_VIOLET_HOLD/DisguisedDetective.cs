using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class DisguisedDetective
    {
        [LeagueCard("JAIL_452", 126627, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Overload = 2;
            card.Power = new Power();
        }
        [LeagueCard("JAIL_452a", 130022, StandardModule = true)]
        [LeagueCard("JAIL_452b", 130023, StandardModule = true)]
        internal static void Side(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
