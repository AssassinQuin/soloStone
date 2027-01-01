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
		private static void Define_DRG_104(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DRG_104] Chenvaala - COST:3 [ATK:2/HP:5]
			// - Race: elemental, Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: After you cast three spells in a turn, summon a 5/5_Elemental.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DRG_104", new CardDef(new Power
			{
				// TODO [DRG_104] Chenvaala && Test: Chenvaala_DRG_104
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
