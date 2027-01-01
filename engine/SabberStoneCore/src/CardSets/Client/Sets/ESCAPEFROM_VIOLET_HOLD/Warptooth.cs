using SabberStoneCore.Actions;
using SabberStoneCore.Model;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Warptooth
    {
        [LeagueCard("JAIL_421", 125803, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            SwapRules.DeclareDamageSummon(card, 4);
        }
    }
}
