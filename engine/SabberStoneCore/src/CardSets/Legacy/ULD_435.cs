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
		private static void Define_ULD_435(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [ULD_435] Naga Sand Witch - COST:5 [ATK:5/HP:5]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Change the Cost
			//       of spells in your hand to (5).
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ULD_435", new CardDef(new Power
			{
				// TODO [ULD_435] Naga Sand Witch && Test: Naga Sand Witch_ULD_435
				InfoCardId = "ULD_435e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
