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
		private static void Define_ULD_266(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [ULD_266] Grandmummy - COST:2 [ATK:1/HP:2]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Reborn</b>
			//        <b>Deathrattle:</b> Give a random
			//       friendly minion +1/+1.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_266", new CardDef(new Power
			{
				// TODO [ULD_266] Grandmummy && Test: Grandmummy_ULD_266
				InfoCardId = "ULD_266e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
