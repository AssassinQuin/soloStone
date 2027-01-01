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
	public partial class UldumCardsGen
	{
		private static void Define_ULD_197(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_197] Quicksand Elemental - COST:2 [ATK:3/HP:2]
			// - Race: elemental, Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Give all enemy minions -2 Attack this_turn.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ULD_197", new CardDef(new Power
			{
				// TODO [ULD_197] Quicksand Elemental && Test: Quicksand Elemental_ULD_197
				InfoCardId = "ULD_197e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
