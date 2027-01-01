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
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_092(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_092] Transmogrifier - COST:2 [ATK:2/HP:3]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: Whenever you draw a card, transform it into a random <b>Legendary</b> minion.
			// --------------------------------------------------------
			cards.Add("DRG_092", new CardDef(new Power
			{
				// TODO [DRG_092] Transmogrifier && Test: Transmogrifier_DRG_092
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
