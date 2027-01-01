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
		private static void Define_DRG_096e2(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- ENCHANTMENT - SHAMAN
			// [DRG_096e2] Smoshing (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: 5/5.
			// --------------------------------------------------------
			cards.Add("DRG_096e2", new CardDef(new Power
			{
				// TODO [DRG_096e2] Smoshing && Test: Smoshing_DRG_096e2
				Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_096e2")
			}));
		}
	}
}
