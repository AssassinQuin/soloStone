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
		private static void Define_DRG_209t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DRG_209t] Nether Drake (*) - COST:6 [ATK:6/HP:6]
			// - Race: dragon, Set: dragons,
			// --------------------------------------------------------
			cards.Add("DRG_209t", new CardDef(new Power
			{
				// TODO [DRG_209t] Nether Drake && Test: Nether Drake_DRG_209t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
