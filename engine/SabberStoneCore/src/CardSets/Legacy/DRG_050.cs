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
		private static void Define_DRG_050(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_050] Devoted Maniac - COST:4 [ATK:2/HP:2]
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Rush</b>
			//       <b>Battlecry:</b> <b>Invoke</b> Galakrond.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - 676 = 1
			// - RUSH = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_050", new CardDef(new Power
			{
				// TODO [DRG_050] Devoted Maniac && Test: Devoted Maniac_DRG_050
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
