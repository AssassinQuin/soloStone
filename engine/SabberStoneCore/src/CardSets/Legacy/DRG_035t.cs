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
		private static void Define_DRG_035t(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [DRG_035t] Sky Pirate (*) - COST:1 [ATK:1/HP:1]
			// - Race: pirate, Set: dragons,
			// --------------------------------------------------------
			cards.Add("DRG_035t", new CardDef(new Power
			{
				// TODO [DRG_035t] Sky Pirate && Test: Sky Pirate_DRG_035t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
