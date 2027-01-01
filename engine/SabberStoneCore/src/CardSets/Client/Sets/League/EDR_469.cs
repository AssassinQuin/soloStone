using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class SlumberingSprite
    {
        [LeagueCard("EDR_469", 114344, StandardModule = true, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // Starts Dormant is printed separately from the runtime DORMANT tag.
            card.Tags.Remove(GameTag.DORMANT);
            card.Tags[(GameTag)1652] = 1;
            // The unified Dormant rule (#289): mode-3 sleep whose EDR_469e condition helper carries the INSPIRE
            // trigger that awakens the parent after its controller uses a Hero Power.
            card.Dormant = new DormantDefinition(null, "EDR_469e");
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
    using System.Collections.Generic;
    using SabberStoneCore.Enchants;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.src.Loader;
    using SabberStoneCore.Tasks.SimpleTasks;
    using SabberStoneCore.Triggers;

    public static partial class DormantCardsGen
    {
        private static void Define_EDR_469(Dictionary<string, CardDef> cards)
        {
            cards.Add("EDR_469", new CardDef());
        }
    }
}
