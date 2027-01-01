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
		private static void Define_ULD_134t(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [ULD_134t] Bee (*) - COST:1 [ATK:1/HP:1]
			// - Race: beast, Set: uldum,
			// --------------------------------------------------------
			cards.Add("ULD_134t", new CardDef(new Power
			{
				// TODO [ULD_134t] Bee && Test: Bee_ULD_134t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
