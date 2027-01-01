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
		private static void Define_DRG_084e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_084e] Tentacle Confusion (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Cost swapped by Tentacled Menace.
			// --------------------------------------------------------
			cards.Add("DRG_084e", new CardDef(new Power
			{
				// TODO [DRG_084e] Tentacle Confusion && Test: Tentacle Confusion_DRG_084e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_084e")
			}));
		}
	}
}
