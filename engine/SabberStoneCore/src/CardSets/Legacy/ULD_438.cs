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
		private static void Define_ULD_438(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [ULD_438] Salhet's Pride - COST:3 [ATK:3/HP:1]
			// - Race: beast, Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Draw two
			//       1-Health minions from your_deck.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("ULD_438", new CardDef(new Power
			{
				// TODO [ULD_438] Salhet's Pride && Test: Salhet's Pride_ULD_438
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
