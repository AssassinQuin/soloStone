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
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_096e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_096e] Smoshing (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Transforming into random <b>Legendary</b> minions.
			// --------------------------------------------------------
			cards.Add("DRG_096e", new CardDef(new Power
			{
				// TODO [DRG_096e] Smoshing && Test: Smoshing_DRG_096e
				InfoCardId = "DRG_096e2",
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_096e")
			}));
		}
	}
}
