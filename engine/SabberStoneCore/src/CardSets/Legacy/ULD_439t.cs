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
		private static void Define_ULD_439t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [ULD_439t] Sandwasp (*) - COST:1 [ATK:2/HP:1]
			// - Race: beast, Set: uldum,
			// --------------------------------------------------------
			cards.Add("ULD_439t", new CardDef(new Power
			{
				// TODO [ULD_439t] Sandwasp && Test: Sandwasp_ULD_439t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
