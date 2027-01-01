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
		private static void Define_ULD_262e(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- ENCHANTMENT - PRIEST
			// [ULD_262e] Amet's Blessing (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Health changed.
			// --------------------------------------------------------
			cards.Add("ULD_262e", new CardDef(new Power
			{
				// TODO [ULD_262e] Amet's Blessing && Test: Amet's Blessing_ULD_262e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_262e")
			}));
		}
	}
}
