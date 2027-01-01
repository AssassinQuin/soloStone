using SabberStoneCore.Actions;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class ToreththeUnbreaking
    {
        [LeagueCard("EDR_258", 114544, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[DeathContextRules.ShieldAura] = 1;
        }
    }
}
