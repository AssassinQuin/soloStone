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
		private static void Define_DRG_238p(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- HERO_POWER - WARRIOR
			// [DRG_238p] Galakrond's Might (*) - COST:2
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Give your hero +3_Attack this turn.
			// --------------------------------------------------------
			cards.Add("DRG_238p", new CardDef(new Power
			{
				// TODO [DRG_238p] Galakrond's Might && Test: Galakrond's Might_DRG_238p
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
