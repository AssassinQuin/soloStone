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
		private static void Define_ULD_702(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_702] Mortuary Machine - COST:5 [ATK:8/HP:8]
			// - Race: mechanical, Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: After your opponent plays a minion, give it <b>Reborn</b>.
			// --------------------------------------------------------
			// RefTag:
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_702", new CardDef(new Power
			{
				// TODO [ULD_702] Mortuary Machine && Test: Mortuary Machine_ULD_702
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
