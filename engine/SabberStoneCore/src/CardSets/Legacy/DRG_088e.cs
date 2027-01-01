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
		private static void Define_DRG_088e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_088e] Conspiracy of Ravens (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: +3 Attack for each other Dread Raven.
			// --------------------------------------------------------
			cards.Add("DRG_088e", new CardDef(new Power
			{
				// TODO [DRG_088e] Conspiracy of Ravens && Test: Conspiracy of Ravens_DRG_088e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_088e")
			}));
		}
	}
}
