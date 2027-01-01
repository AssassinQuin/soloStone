using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Standard
{
	public static partial class StandardProofCardsGen
	{
		private static void Define_HERO_01bp(Dictionary<string, CardDef> cards)
		{
			cards.Add("HERO_01bp", cards["CS2_102"]);
		}
	}
}
