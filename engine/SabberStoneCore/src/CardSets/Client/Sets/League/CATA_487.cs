using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Raincaller
    {
        [LeagueCard("CATA_487", 123419, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // Positive resolved spell damage is dispatched by StatDamageRules; state lives in exported actors.
        }
    }
}
