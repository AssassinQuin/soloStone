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
		private static void Define_DRG_401e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_401e] Grizzled Power (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Swap Hero Powers with your opponent next turn.
			// --------------------------------------------------------
			cards.Add("DRG_401e", new CardDef(new Power
			{
				// TODO [DRG_401e] Grizzled Power && Test: Grizzled Power_DRG_401e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_401e")
			}));
		}
	}
}
