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
		private static void Define_DRG_109(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DRG_109] Mana Giant - COST:8 [ATK:8/HP:8]
			// - Race: elemental, Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]Costs (1) less for each
			//       card you've played this
			//       game that didn't start
			//       in your deck.
			// --------------------------------------------------------
			cards.Add("DRG_109", new CardDef(new Power
			{
				// TODO [DRG_109] Mana Giant && Test: Mana Giant_DRG_109
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
