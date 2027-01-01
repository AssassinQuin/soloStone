using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class UldumCardsGen
	{
		private static void Define_ULD_167(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [ULD_167] Diseased Vulture - COST:4 [ATK:3/HP:5]
			// - Race: beast, Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: After your hero takes damage on your turn, summon a random
			//       3-Cost minion.
			// --------------------------------------------------------
			cards.Add("ULD_167", new CardDef(new Power
			{
				// TODO [ULD_167] Diseased Vulture && Test: Diseased Vulture_ULD_167
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
