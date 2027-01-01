using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CoreRavenIdol
    {
        [LeagueCard("Core_LOE_115", 113109, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ChooseOneOptions = new[] { "LOE_115a", "LOE_115b" };
            card.PrivateChooseOneOffer = true;
        }
    }
}
