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
		private static void Define_DRG_257e3(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_257e3] Ready to Hatch! (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Reduced Cost.
			// --------------------------------------------------------
			cards.Add("DRG_257e3", new CardDef(new Power
			{
				// TODO [DRG_257e3] Ready to Hatch! && Test: Ready to Hatch!_DRG_257e3
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_257e3")
			}));
		}
	}
}
