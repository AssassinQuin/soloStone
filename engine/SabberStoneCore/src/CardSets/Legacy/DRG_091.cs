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
		private static void Define_DRG_091(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_091] Shu'ma - COST:7 [ATK:1/HP:7]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: At the end of your turn,
			//       fill your board with 1/1_Tentacles.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DRG_091", new CardDef(new Power
			{
				// TODO [DRG_091] Shu'ma && Test: Shu'ma_DRG_091
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
