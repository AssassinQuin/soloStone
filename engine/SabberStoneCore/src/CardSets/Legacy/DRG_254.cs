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
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_254(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [DRG_254] Primordial Explorer - COST:3 [ATK:2/HP:3]
			// - Race: dragon, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Poisonous</b>
			//       <b>Battlecry:</b> <b>Discover</b> a Dragon.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - POISONOUS = 1
			// - DISCOVER = 1
			// - USE_DISCOVER_VISUALS = 1
			// --------------------------------------------------------
			cards.Add("DRG_254", new CardDef(new Power
			{
				// TODO [DRG_254] Primordial Explorer && Test: Primordial Explorer_DRG_254
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
