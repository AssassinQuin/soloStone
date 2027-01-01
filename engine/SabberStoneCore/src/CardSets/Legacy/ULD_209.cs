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
		private static void Define_ULD_209(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_209] Vulpera Scoundrel - COST:3 [ATK:2/HP:3]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry</b>: <b>Discover</b> a spell or pick a mystery choice.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - DISCOVER = 1
			// - USE_DISCOVER_VISUALS = 1
			// --------------------------------------------------------
			cards.Add("ULD_209", new CardDef(new Power
			{
				// TODO [ULD_209] Vulpera Scoundrel && Test: Vulpera Scoundrel_ULD_209
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
