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
		private static void Define_ULD_309(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_309] Dwarven Archaeologist - COST:2 [ATK:2/HP:3]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: After you <b>Discover</b> a card, reduce its cost by (1).
			// --------------------------------------------------------
			// RefTag:
			// - DISCOVER = 1
			// --------------------------------------------------------
			cards.Add("ULD_309", new CardDef(new Power
			{
				// TODO [ULD_309] Dwarven Archaeologist && Test: Dwarven Archaeologist_ULD_309
				InfoCardId = "ULD_309e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
