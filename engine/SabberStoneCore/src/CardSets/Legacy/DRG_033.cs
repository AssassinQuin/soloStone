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
		private static void Define_DRG_033(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [DRG_033] Candle Breath - COST:6
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: Draw 3 cards. Costs (3)_less while you're holding a Dragon.
			// --------------------------------------------------------
			cards.Add("DRG_033", new CardDef(new Power
			{
				// TODO [DRG_033] Candle Breath && Test: Candle Breath_DRG_033
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
