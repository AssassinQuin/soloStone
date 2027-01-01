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
		private static void Define_DRG_104t2(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DRG_104t2] Snow Elemental (*) - COST:5 [ATK:5/HP:5]
			// - Race: elemental, Set: dragons,
			// --------------------------------------------------------
			cards.Add("DRG_104t2", new CardDef(new Power
			{
				// TODO [DRG_104t2] Snow Elemental && Test: Snow Elemental_DRG_104t2
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
