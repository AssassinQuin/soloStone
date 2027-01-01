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
		private static void Define_DRG_088(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_088] Dread Raven - COST:3 [ATK:3/HP:4]
			// - Race: beast, Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: Has +3 Attack for each other Dread Raven you_control.
			// --------------------------------------------------------
			// GameTag:
			// - AURA = 1
			// --------------------------------------------------------
			cards.Add("DRG_088", new CardDef(new Power
			{
				// TODO [DRG_088] Dread Raven && Test: Dread Raven_DRG_088
				InfoCardId = "DRG_088e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
