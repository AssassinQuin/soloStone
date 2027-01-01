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
		private static void Define_DRG_660(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ HERO - PRIEST
			// [DRG_660] Galakrond, the Unspeakable - COST:7 [ATK:0/HP:30]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Destroy 1
			//       random enemy minion.
			//       <i>(@)</i>
			// --------------------------------------------------------
			// GameTag:
			// - TAG_SCRIPT_DATA_NUM_2 = 2
			// - ELITE = 1
			// - BATTLECRY = 1
			// - ARMOR = 5
			// - HERO_POWER = 55810
			// - 676 = 1
			// - GALAKROND_HERO_CARD = 1
			// --------------------------------------------------------
			cards.Add("DRG_660", new CardDef(new Power
			{
				// TODO [DRG_660] Galakrond, the Unspeakable && Test: Galakrond, the Unspeakable_DRG_660
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
