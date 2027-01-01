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
		private static void Define_ULD_292a(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [ULD_292a] Focused Burst (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Gain +2/+2.
			// --------------------------------------------------------
			cards.Add("ULD_292a", new CardDef(new Power
			{
				// TODO [ULD_292a] Focused Burst && Test: Focused Burst_ULD_292a
				InfoCardId = "ULD_292ae",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
