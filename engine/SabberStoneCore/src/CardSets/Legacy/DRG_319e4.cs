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
		private static void Define_DRG_319e4(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_319e4] Treant Powerup (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Your Treants have +1/+1.
			// --------------------------------------------------------
			cards.Add("DRG_319e4", new CardDef(new Power
			{
				// TODO [DRG_319e4] Treant Powerup && Test: Treant Powerup_DRG_319e4
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_319e4")
			}));
		}
	}
}
