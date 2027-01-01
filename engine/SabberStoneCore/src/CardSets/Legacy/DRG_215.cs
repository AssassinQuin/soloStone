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
		private static void Define_DRG_215(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [DRG_215] Storm's Wrath - COST:1
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: Give your minions +1/+1.
			//       <b>Overload:</b> (1)
			// --------------------------------------------------------
			// GameTag:
			// - OVERLOAD = 1
			// --------------------------------------------------------
			cards.Add("DRG_215", new CardDef(new Power
			{
				// TODO [DRG_215] Storm's Wrath && Test: Storm's Wrath_DRG_215
				InfoCardId = "DRG_215e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
