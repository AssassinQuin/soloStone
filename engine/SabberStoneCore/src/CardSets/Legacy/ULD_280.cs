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
		private static void Define_ULD_280(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [ULD_280] Sahket Sapper - COST:4 [ATK:4/HP:4]
			// - Race: pirate, Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Return a _random enemy minion to_ your_opponent's_hand.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("ULD_280", new CardDef(new Power
			{
				// TODO [ULD_280] Sahket Sapper && Test: Sahket Sapper_ULD_280
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
