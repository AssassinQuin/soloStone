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
		private static void Define_ULD_711t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [ULD_711t] Stone Golem (*) - COST:3 [ATK:4/HP:3]
			// - Set: uldum,
			// --------------------------------------------------------
			cards.Add("ULD_711t", new CardDef(new Power
			{
				// TODO [ULD_711t] Stone Golem && Test: Stone Golem_ULD_711t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
