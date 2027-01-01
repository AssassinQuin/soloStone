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
		private static void Define_ULD_162t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [ULD_162t] EVIL Demon (*) - COST:5 [ATK:5/HP:5]
			// - Race: demon, Set: uldum,
			// --------------------------------------------------------
			cards.Add("ULD_162t", new CardDef(new Power
			{
				// TODO [ULD_162t] EVIL Demon && Test: EVIL Demon_ULD_162t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
