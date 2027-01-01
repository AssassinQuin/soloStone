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
		private static void Define_DRG_099t3(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [DRG_099t3] Domination (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Give your other minions +2/+2.
			// --------------------------------------------------------
			// GameTag:
			// - 1200 = 1
			// --------------------------------------------------------
			cards.Add("DRG_099t3", new CardDef(new Power
			{
				// TODO [DRG_099t3] Domination && Test: Domination_DRG_099t3
				InfoCardId = "DRG_099t3e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
