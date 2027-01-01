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
		private static void Define_ULD_131p(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------- HERO_POWER - DRUID
			// [ULD_131p] Ossirian Tear (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: <b>Passive Hero Power</b>
			//       Your <b>Choose One</b> cards have both effects combined.
			// --------------------------------------------------------
			// GameTag:
			// - HIDE_STATS = 1
			// --------------------------------------------------------
			cards.Add("ULD_131p", new CardDef(new Power
			{
				// TODO [ULD_131p] Ossirian Tear && Test: Ossirian Tear_ULD_131p
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
