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
		private static void Define_ULD_328(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [ULD_328] Clever Disguise - COST:2
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: Add 2 random spells from another class to_your hand.
			// --------------------------------------------------------
			cards.Add("ULD_328", new CardDef(new Power
			{
				// TODO [ULD_328] Clever Disguise && Test: Clever Disguise_ULD_328
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
