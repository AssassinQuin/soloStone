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
		private static void Define_TLC_226(Dictionary<string, CardDef> cards, ISimpleTask kindredCopy)
		{
			cards.Add("TLC_226", new CardDef(new Power
			{
				PowerTask = kindredCopy,
				DeathrattleTask = ComplexTask.DrawFromDeck(1, SelfCondition.IsSpell)
			}));
		}
	}
}
