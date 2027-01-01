using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class WhelpOfTheInfinite
    {
        internal const int DbfId = 120856;
        [LeagueCard("TIME_045", DbfId, StandardModule = true, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // Pinned presentation metadata correction; replay migration audited in docs/reports/b14-k2-corrections.md.
            card.Tags[(GameTag)2355] = 1;
            card.Tags[(GameTag)2589] = 1;
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
	using System.Collections.Generic;
	using SabberStoneCore.Auras;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model;
	using SabberStoneCore.src.Loader;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;

	public static partial class StandardProofCardsGen
	{
		private static void Define_TIME_045(Dictionary<string, CardDef> cards)
		{
			cards.Add("TIME_045", new CardDef());
		}
	}
}
