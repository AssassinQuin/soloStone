using SabberStoneCore.Actions;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class SandfuryAura
    {
        [LeagueCard("CATA_480", 123691, StandardModule = true)]
        internal static void Configure(Card card) => AuraSpellRules.Declare(card);
    }
}
