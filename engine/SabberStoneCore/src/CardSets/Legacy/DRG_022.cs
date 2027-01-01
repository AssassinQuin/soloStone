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
		private static void Define_DRG_022(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [DRG_022] Ramming Speed - COST:3
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: Force a minion to attack one of its neighbors.
			// --------------------------------------------------------
			cards.Add("DRG_022", new CardDef(new Power
			{
				// TODO [DRG_022] Ramming Speed && Test: Ramming Speed_DRG_022
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
