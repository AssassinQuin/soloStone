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
		private static void Define_DRG_225e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_225e] Mechanical Might (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: +1 Attack from Sky Claw.
			// --------------------------------------------------------
			cards.Add("DRG_225e", new CardDef(new Power
			{
				// TODO [DRG_225e] Mechanical Might && Test: Mechanical Might_DRG_225e
				Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_225e")
			}));
		}
	}
}
