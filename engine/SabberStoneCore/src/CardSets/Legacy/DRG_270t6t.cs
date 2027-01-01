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
		private static void Define_DRG_270t6t(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DRG_270t6t] Malygos's Sheep (*) - COST:1 [ATK:1/HP:1]
			// - Race: beast, Fac: neutral, Set: dragons,
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DRG_270t6t", new CardDef(new Power
			{
				// TODO [DRG_270t6t] Malygos's Sheep && Test: Malygos's Sheep_DRG_270t6t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
