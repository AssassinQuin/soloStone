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
		private static void Define_DRG_203(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DRG_203] Veiled Worshipper - COST:4 [ATK:5/HP:4]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> If you've <b>Invoked</b>
			//       twice, draw 3 cards.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - 676 = 1
			// --------------------------------------------------------
			// RefTag:
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_203", new CardDef(new Power
			{
				// TODO [DRG_203] Veiled Worshipper && Test: Veiled Worshipper_DRG_203
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
