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
		private static void Define_DRG_250(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [DRG_250] Fiendish Rites - COST:3
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Invoke</b> Galakrond.
			//       Give your minions +1_Attack.
			// --------------------------------------------------------
			// GameTag:
			// - 676 = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_250", new CardDef(new Power
			{
				// TODO [DRG_250] Fiendish Rites && Test: Fiendish Rites_DRG_250
				InfoCardId = "DRG_250e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
