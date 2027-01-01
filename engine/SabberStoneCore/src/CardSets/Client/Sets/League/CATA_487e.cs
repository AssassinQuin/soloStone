using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Raincaller
    {
        [LeagueCard("CATA_487e", 126249, StandardModule = true)]
        internal static void ConfigureAttack(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
        }
    }
}
