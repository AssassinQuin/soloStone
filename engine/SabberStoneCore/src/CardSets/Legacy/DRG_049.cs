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
		private static void Define_DRG_049(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_049] Tasty Flyfish - COST:2 [ATK:2/HP:2]
			// - Race: murloc, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Give a Dragon in your hand +2/+2.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DRG_049", new CardDef(new Power
			{
				// TODO [DRG_049] Tasty Flyfish && Test: Tasty Flyfish_DRG_049
				InfoCardId = "DRG_049e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
