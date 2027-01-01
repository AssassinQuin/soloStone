using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class H1GrommashHellscream
    {
        [LeagueCard("CORE_EX1_414", 69643, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new EnrageEffect(AuraType.SELF, "EX1_414e") };
        }
    }
}
