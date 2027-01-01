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
		private static void Define_DRG_096(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DRG_096] Bandersmosh - COST:5 [ATK:5/HP:5]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]Each turn this is in your
			//       hand, transform it into a
			//       5/5 copy of a random
			//       <b>Legendary</b> minion.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DRG_096", new CardDef(new Power
			{
				// TODO [DRG_096] Bandersmosh && Test: Bandersmosh_DRG_096
				InfoCardId = "DRG_096e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
