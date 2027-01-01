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
		private static void Define_ULD_500(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [ULD_500] Sir Finley of the Sands - COST:2 [ATK:2/HP:3]
			// - Race: murloc, Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> If your deck has
			//       no duplicates, <b>Discover</b> an
			//       upgraded Hero Power.
			// --------------------------------------------------------
			// Entourage: AT_132_DRUID, AT_132_HUNTER, AT_132_MAGE, AT_132_PALADIN, AT_132_PRIEST, AT_132_SHAMAN, AT_132_ROGUE, AT_132_WARLOCK, AT_132_WARRIOR
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// - DISCOVER = 1
			// - USE_DISCOVER_VISUALS = 1
			// --------------------------------------------------------
			cards.Add("ULD_500", new CardDef(new[] {"AT_132_DRUID","AT_132_HUNTER","AT_132_MAGE","AT_132_PALADIN","AT_132_PRIEST","AT_132_SHAMAN","AT_132_ROGUE","AT_132_WARLOCK","AT_132_WARRIOR"}, new Power
			{
				// TODO [ULD_500] Sir Finley of the Sands && Test: Sir Finley of the Sands_ULD_500
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
