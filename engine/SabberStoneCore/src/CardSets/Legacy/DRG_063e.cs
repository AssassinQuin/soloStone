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
		private static void Define_DRG_063e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_063e] Poaching (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: +4/+4 and <b>Rush</b>.
			// --------------------------------------------------------
			cards.Add("DRG_063e", new CardDef(new Power
			{
				// TODO [DRG_063e] Poaching && Test: Poaching_DRG_063e
				Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_063e")
			}));
		}
	}
}
