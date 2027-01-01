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
		private static void Define_DRG_600(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- HERO - WARLOCK
			// [DRG_600] Galakrond, the Wretched - COST:7 [ATK:0/HP:30]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Summon
			//       1 random Demon.
			//       <i>(@)</i>
			// --------------------------------------------------------
			// GameTag:
			// - TAG_SCRIPT_DATA_NUM_2 = 2
			// - ELITE = 1
			// - BATTLECRY = 1
			// - ARMOR = 5
			// - HERO_POWER = 55807
			// - 676 = 1
			// - GALAKROND_HERO_CARD = 1
			// --------------------------------------------------------
			cards.Add("DRG_600", new CardDef(new Power
			{
				// TODO [DRG_600] Galakrond, the Wretched && Test: Galakrond, the Wretched_DRG_600
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
