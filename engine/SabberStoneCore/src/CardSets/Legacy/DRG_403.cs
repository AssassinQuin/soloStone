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
		private static void Define_DRG_403(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_403] Blowtorch Saboteur - COST:3 [ATK:3/HP:4]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Your opponent's next Hero Power costs (3).
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_403", new CardDef(new Power
			{
				// TODO [DRG_403] Blowtorch Saboteur && Test: Blowtorch Saboteur_DRG_403
				InfoCardId = "DRG_403e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
