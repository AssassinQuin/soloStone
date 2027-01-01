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
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_311(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DRG_311] Treenforcements - COST:1
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Choose One -</b> Give a
			//       minion +2 Health and
			//       <b>Taunt</b>; or Summon a
			//       2/2 Treant.
			// --------------------------------------------------------
			// GameTag:
			// - CHOOSE_ONE = 1
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("DRG_311", new CardDef(new Power
			{
				// TODO [DRG_311] Treenforcements && Test: Treenforcements_DRG_311
				InfoCardId = "DRG_311e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
