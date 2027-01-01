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
		private static void Define_DRG_030(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [DRG_030] Praise Galakrond! - COST:1
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: [x]Give a minion +1 Attack.
			//       <b>Invoke</b> Galakrond.
			// --------------------------------------------------------
			// GameTag:
			// - 676 = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_030", new CardDef(new Power
			{
				// TODO [DRG_030] Praise Galakrond! && Test: Praise Galakrond!_DRG_030
				InfoCardId = "DRG_030e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
