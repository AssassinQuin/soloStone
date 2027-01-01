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
		private static void Define_DRG_401(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_401] Grizzled Wizard - COST:2 [ATK:3/HP:2]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Swap Hero Powers with your opponent until your next turn.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_401", new CardDef(new Power
			{
				// TODO [DRG_401] Grizzled Wizard && Test: Grizzled Wizard_DRG_401
				InfoCardId = "DRG_401e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
