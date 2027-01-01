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
		private static void Define_ULD_163e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - WARLOCK
			// [ULD_163e] Expired Goods (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Discarded {0}.
			// --------------------------------------------------------
			cards.Add("ULD_163e", new CardDef(new Power
			{
				// TODO [ULD_163e] Expired Goods && Test: Expired Goods_ULD_163e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_163e")
			}));
		}
	}
}
