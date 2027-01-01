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
		private static void Define_ULD_276(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [ULD_276] EVIL Totem - COST:2 [ATK:0/HP:2]
			// - Race: totem, Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: At the end of your turn,
			//       add a <b>Lackey</b> to your hand.
			// --------------------------------------------------------
			// GameTag:
			// - 1359 = 1
			// --------------------------------------------------------
			// RefTag:
			// - MARK_OF_EVIL = 1
			// --------------------------------------------------------
			cards.Add("ULD_276", new CardDef(new Power
			{
				// TODO [ULD_276] EVIL Totem && Test: EVIL Totem_ULD_276
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
