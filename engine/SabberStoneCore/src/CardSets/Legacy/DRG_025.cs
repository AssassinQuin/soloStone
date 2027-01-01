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
		private static void Define_DRG_025(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - WARRIOR
			// [DRG_025] Ancharrr - COST:3 [ATK:2/HP:0]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: After your hero attacks, draw a Pirate from your_deck.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DURABILITY = 3
			// --------------------------------------------------------
			cards.Add("DRG_025", new CardDef(new Power
			{
				// TODO [DRG_025] Ancharrr && Test: Ancharrr_DRG_025
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
