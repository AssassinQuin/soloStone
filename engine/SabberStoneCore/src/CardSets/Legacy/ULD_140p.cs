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
		private static void Define_ULD_140p(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- HERO_POWER - WARLOCK
			// [ULD_140p] Tome of Origination (*) - COST:2
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Draw a card.
			//       It costs (0).
			// --------------------------------------------------------
			cards.Add("ULD_140p", new CardDef(new Power
			{
				// TODO [ULD_140p] Tome of Origination && Test: Tome of Origination_ULD_140p
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
