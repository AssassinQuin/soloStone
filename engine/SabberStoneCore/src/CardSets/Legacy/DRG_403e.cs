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
		private static void Define_DRG_403e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_403e] Hot Hot Hot! (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Costs (3).
			// --------------------------------------------------------
			cards.Add("DRG_403e", new CardDef(new Power
			{
				// TODO [DRG_403e] Hot Hot Hot! && Test: Hot Hot Hot!_DRG_403e
				Enchant = new Enchant(Effects.SetCost(3))
			}));
		}
	}
}
