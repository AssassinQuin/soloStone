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
		private static void Define_ULD_198(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_198] Conjured Mirage - COST:4 [ATK:3/HP:10]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Taunt</b>
			//       At the start of your turn, shuffle this minion into your deck.
			// --------------------------------------------------------
			// GameTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("ULD_198", new CardDef(new Power
			{
				// TODO [ULD_198] Conjured Mirage && Test: Conjured Mirage_ULD_198
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
