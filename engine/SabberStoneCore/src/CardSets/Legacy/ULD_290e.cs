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
		private static void Define_ULD_290e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [ULD_290e] Erudite (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Increased stats from History Buff.
			// --------------------------------------------------------
			cards.Add("ULD_290e", new CardDef(new Power
			{
				// TODO [ULD_290e] Erudite && Test: Erudite_ULD_290e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_290e")
			}));
		}
	}
}
