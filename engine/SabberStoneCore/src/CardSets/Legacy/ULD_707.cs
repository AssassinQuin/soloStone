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
		private static void Define_ULD_707(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [ULD_707] Plague of Wrath - COST:5
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: Destroy all damaged minions.
			// --------------------------------------------------------
			// GameTag:
			// - 858 = 41425
			// --------------------------------------------------------
			cards.Add("ULD_707", new CardDef(new Power
			{
				// TODO [ULD_707] Plague of Wrath && Test: Plague of Wrath_ULD_707
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
