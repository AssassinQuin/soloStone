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
		private static void Define_ULD_168e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - WARLOCK
			// [ULD_168e] Lackey Empowerment (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Your <b>Lackeys</b> are 4/4.
			// --------------------------------------------------------
			cards.Add("ULD_168e", new CardDef(new Power
			{
				// TODO [ULD_168e] Lackey Empowerment && Test: Lackey Empowerment_ULD_168e
				InfoCardId = "ULD_168e2",
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_168e")
			}));
		}
	}
}
