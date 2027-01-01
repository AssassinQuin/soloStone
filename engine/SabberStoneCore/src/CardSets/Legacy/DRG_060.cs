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
		private static void Define_DRG_060(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_060] Fire Hawk - COST:3 [ATK:1/HP:3]
			// - Race: elemental, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Gain +1 Attack for each card in your opponent's hand.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_060", new CardDef(new Power
			{
				// TODO [DRG_060] Fire Hawk && Test: Fire Hawk_DRG_060
				InfoCardId = "DRG_060e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
