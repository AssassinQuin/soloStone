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
		private static void Define_ULD_173e(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- ENCHANTMENT - SHAMAN
			// [ULD_173e] Vessina's Devotion (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Vessina is granting this minion +2_Attack.
			// --------------------------------------------------------
			cards.Add("ULD_173e", new CardDef(new Power
			{
				// TODO [ULD_173e] Vessina's Devotion && Test: Vessina's Devotion_ULD_173e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_173e")
			}));
		}
	}
}
