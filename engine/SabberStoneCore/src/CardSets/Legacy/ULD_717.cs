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
		private static void Define_ULD_717(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [ULD_717] Plague of Flames - COST:1
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]Destroy all your minions.
			//       For each one, destroy a
			//       random enemy minion.
			// --------------------------------------------------------
			cards.Add("ULD_717", new CardDef(new Power
			{
				// TODO [ULD_717] Plague of Flames && Test: Plague of Flames_ULD_717
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
