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
		private static void Define_ULD_410e(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- ENCHANTMENT - HUNTER
			// [ULD_410e] Weaved (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Costs (5) less.
			// --------------------------------------------------------
			cards.Add("ULD_410e", new CardDef(new Power
			{
				// TODO [ULD_410e] Weaved && Test: Weaved_ULD_410e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_410e")
			}));
		}
	}
}
