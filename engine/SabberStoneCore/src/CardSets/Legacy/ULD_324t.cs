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
	public partial class UldumCardsGen
	{
		private static void Define_ULD_324t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [ULD_324t] Worthless Imp (*) - COST:1 [ATK:1/HP:1]
			// - Race: demon, Set: uldum,
			// --------------------------------------------------------
			cards.Add("ULD_324t", new CardDef(new Power
			{
				// TODO [ULD_324t] Worthless Imp && Test: Worthless Imp_ULD_324t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
