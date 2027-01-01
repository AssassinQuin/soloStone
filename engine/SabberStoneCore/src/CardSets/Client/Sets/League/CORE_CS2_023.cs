using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class ArcaneIntellect
    {
        [LeagueCard("CORE_CS2_023", 69500, StandardModule = true, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            // Retain the existing DrawTask and frozen legacy pool membership; correct current-printing metadata.
            card.Implemented = true;
            card.Tags[(GameTag)201] = 3;
            card.Tags[(GameTag)251] = 1;
            card.Tags[(GameTag)268] = 2;
            card.Tags[(GameTag)858] = 555;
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
		private static void Define_CORE_CS2_023(Dictionary<string, CardDef> cards)
		{
			cards.Add("CORE_CS2_023", cards["CS2_023"]);
		}
	}
}
