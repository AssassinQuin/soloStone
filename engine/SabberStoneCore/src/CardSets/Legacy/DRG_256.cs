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
		private static void Define_DRG_256(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [DRG_256] Dragonbane - COST:4 [ATK:3/HP:5]
			// - Race: mechanical, Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: After you use your Hero Power, deal 5 damage to a random enemy.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DRG_256", new CardDef(new Power
			{
				// TODO [DRG_256] Dragonbane && Test: Dragonbane_DRG_256
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
