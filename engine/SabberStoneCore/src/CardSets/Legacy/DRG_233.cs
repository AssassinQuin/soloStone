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
		private static void Define_DRG_233(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - PALADIN
			// [DRG_233] Sand Breath - COST:1
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: [x]Give a minion +1/+2.
			//       Give it <b>Divine Shield</b> if
			//       you're holding a Dragon.
			// --------------------------------------------------------
			// RefTag:
			// - DIVINE_SHIELD = 1
			// --------------------------------------------------------
			cards.Add("DRG_233", new CardDef(new Power
			{
				// TODO [DRG_233] Sand Breath && Test: Sand Breath_DRG_233
				InfoCardId = "DRG_233e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
