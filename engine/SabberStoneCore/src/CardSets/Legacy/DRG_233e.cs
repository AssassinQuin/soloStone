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
		private static void Define_DRG_233e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_233e] Sand Breath (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: +1/+2.
			// --------------------------------------------------------
			cards.Add("DRG_233e", new CardDef(new Power
			{
				// TODO [DRG_233e] Sand Breath && Test: Sand Breath_DRG_233e
				Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_233e")
			}));
		}
	}
}
