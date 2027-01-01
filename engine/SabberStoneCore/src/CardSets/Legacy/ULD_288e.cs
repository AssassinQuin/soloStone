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
		private static void Define_ULD_288e(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ ENCHANTMENT - DRUID
			// [ULD_288e] Buried (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Anka, the Buried made this 1/1.
			// --------------------------------------------------------
			cards.Add("ULD_288e", new CardDef(new Power
			{
				// TODO [ULD_288e] Buried && Test: Buried_ULD_288e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_288e")
			}));
		}
	}
}
