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
		private static void Define_DRG_238t12t2(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DRG_238t12t2] Draconic Imp (*) - COST:1 [ATK:1/HP:1]
			// - Race: demon, Set: dragons,
			// --------------------------------------------------------
			cards.Add("DRG_238t12t2", new CardDef(new Power
			{
				// TODO [DRG_238t12t2] Draconic Imp && Test: Draconic Imp_DRG_238t12t2
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
