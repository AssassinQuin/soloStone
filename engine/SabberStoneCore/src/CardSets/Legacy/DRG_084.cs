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
		private static void Define_DRG_084(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_084] Tentacled Menace - COST:5 [ATK:6/HP:5]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Each player draws a card. Swap their_Costs.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_084", new CardDef(new Power
			{
				// TODO [DRG_084] Tentacled Menace && Test: Tentacled Menace_DRG_084
				InfoCardId = "DRG_084e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
