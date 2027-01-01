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
		private static void Define_ULD_179e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [ULD_179e] Commanded (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Phalanx Commander is granting this +2 Attack.
			// --------------------------------------------------------
			cards.Add("ULD_179e", new CardDef(new Power
			{
				// TODO [ULD_179e] Commanded && Test: Commanded_ULD_179e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_179e")
			}));
		}
	}
}
