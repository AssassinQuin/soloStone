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
		private static void Define_ULD_256e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [ULD_256e] Frayed (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: +2/+2 from Into the Fray.
			// --------------------------------------------------------
			cards.Add("ULD_256e", new CardDef(new Power
			{
				// TODO [ULD_256e] Frayed && Test: Frayed_ULD_256e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_256e")
			}));
		}
	}
}
