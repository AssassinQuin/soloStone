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
		private static void Define_ULD_168e3(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - WARLOCK
			// [ULD_168e3] Lackey Empowerment (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: 4/4.
			// --------------------------------------------------------
			// GameTag:
			// - ENCHANTMENT_INVISIBLE = 1
			// --------------------------------------------------------
			cards.Add("ULD_168e3", new CardDef(new Power
			{
				// TODO [ULD_168e3] Lackey Empowerment && Test: Lackey Empowerment_ULD_168e3
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_168e3")
			}));
		}
	}
}
