using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Raincaller
    {
        [LeagueCard("CATA_487", 123419, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // Positive resolved spell damage is dispatched by StatDamageRules; state lives in exported actors.
        }
        [LeagueCard("CATA_487e", 126249, StandardModule = true)]
        internal static void ConfigureAttack(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
        }
        [LeagueCard("CATA_487e1", 131270, StandardModule = true)]
        internal static void ConfigureLock(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
