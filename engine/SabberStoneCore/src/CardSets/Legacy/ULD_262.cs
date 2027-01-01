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
		private static void Define_ULD_262(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [ULD_262] High Priest Amet - COST:4 [ATK:2/HP:7]
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]Whenever you summon a
			//       minion, set its Health equal
			//       to this minion's.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("ULD_262", new CardDef(new Power
			{
				// TODO [ULD_262] High Priest Amet && Test: High Priest Amet_ULD_262
				InfoCardId = "ULD_262e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
