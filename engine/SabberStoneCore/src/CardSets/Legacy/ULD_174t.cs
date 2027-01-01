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
		private static void Define_ULD_174t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_174t] Sea Serpent (*) - COST:3 [ATK:3/HP:4]
			// - Race: beast, Set: uldum,
			// --------------------------------------------------------
			cards.Add("ULD_174t", new CardDef(new Power
			{
				// TODO [ULD_174t] Sea Serpent && Test: Sea Serpent_ULD_174t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
