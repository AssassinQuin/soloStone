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
		private static void Define_DINO_435(Dictionary<string, CardDef> cards, ISimpleTask kindredCopy)
		{
			cards.Add("DINO_435", new CardDef(new Power { PowerTask = kindredCopy }));
		}
	}
}
