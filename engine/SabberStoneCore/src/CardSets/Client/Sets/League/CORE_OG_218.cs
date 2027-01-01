using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class H1BloodhoofBrave
    {
        [LeagueCard("CORE_OG_218", 76303, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new EnrageEffect(AuraType.SELF, "OG_218e") };
        }
    }
}
