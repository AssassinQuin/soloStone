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
		private static void Define_DRG_095e(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- ENCHANTMENT - HUNTER
			// [DRG_095e] Intimidated (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Health changed to 1.
			// --------------------------------------------------------
			cards.Add("DRG_095e", new CardDef(new Power
			{
				// TODO [DRG_095e] Intimidated && Test: Intimidated_DRG_095e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_095e")
			}));
		}
	}
}
