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
		private static void Define_DRG_058(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_058] Wing Commander - COST:4 [ATK:2/HP:5]
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: Has +2 Attack for each Dragon in your hand.
			// --------------------------------------------------------
			cards.Add("DRG_058", new CardDef(new Power
			{
				// TODO [DRG_058] Wing Commander && Test: Wing Commander_DRG_058
				InfoCardId = "DRG_058e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
