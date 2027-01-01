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
		private static void Define_DRG_401d(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [DRG_401d] Grizzled Power Dummy (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Dummy Hook Up for DRG_401e
			// --------------------------------------------------------
			// GameTag:
			// - HIDE_WATERMARK = 1
			// - 1200 = 1
			// --------------------------------------------------------
			cards.Add("DRG_401d", new CardDef(new Power
			{
				// TODO [DRG_401d] Grizzled Power Dummy && Test: Grizzled Power Dummy_DRG_401d
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
