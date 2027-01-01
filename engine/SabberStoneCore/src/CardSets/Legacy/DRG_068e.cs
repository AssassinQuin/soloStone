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
		private static void Define_DRG_068e(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- ENCHANTMENT - SHAMAN
			// [DRG_068e] Toasty (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Can't be <b>Frozen</b>.
			// --------------------------------------------------------
			cards.Add("DRG_068e", new CardDef(new Power
			{
				// TODO [DRG_068e] Toasty && Test: Toasty_DRG_068e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_068e")
			}));
		}
	}
}
