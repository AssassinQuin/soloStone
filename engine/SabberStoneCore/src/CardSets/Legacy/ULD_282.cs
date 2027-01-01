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
		private static void Define_ULD_282(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_282] Jar Dealer - COST:1 [ATK:1/HP:1]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: [x]<b>Deathrattle:</b> Add a random
			//       1-Cost minion to your hand.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("ULD_282", new CardDef(new Power
			{
				// TODO [ULD_282] Jar Dealer && Test: Jar Dealer_ULD_282
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
