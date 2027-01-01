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
		private static void Define_DRG_235d(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [DRG_235d] Dragonrider Talritha Effect Dummy (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// GameTag:
			// - HIDE_WATERMARK = 1
			// - 1200 = 1
			// --------------------------------------------------------
			cards.Add("DRG_235d", new CardDef(new Power
			{
				// TODO [DRG_235d] Dragonrider Talritha Effect Dummy && Test: Dragonrider Talritha Effect Dummy_DRG_235d
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
