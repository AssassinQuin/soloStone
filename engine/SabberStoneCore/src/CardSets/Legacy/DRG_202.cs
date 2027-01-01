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
		private static void Define_DRG_202(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DRG_202] Dragonblight Cultist - COST:3 [ATK:1/HP:1]
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> <b>Invoke</b> Galakrond.
			//       Gain +1 Attack for each
			//       other friendly minion.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - 676 = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_202", new CardDef(new Power
			{
				// TODO [DRG_202] Dragonblight Cultist && Test: Dragonblight Cultist_DRG_202
				InfoCardId = "DRG_202e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
