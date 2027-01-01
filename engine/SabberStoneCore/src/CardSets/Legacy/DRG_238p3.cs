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
		private static void Define_DRG_238p3(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- HERO_POWER - WARLOCK
			// [DRG_238p3] Galakrond's Malice (*) - COST:2
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: [x]<b>Hero Power</b>
			//       Summon two 1/1 Imps.
			// --------------------------------------------------------
			cards.Add("DRG_238p3", new CardDef(new Power
			{
				// TODO [DRG_238p3] Galakrond's Malice && Test: Galakrond's Malice_DRG_238p3
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
