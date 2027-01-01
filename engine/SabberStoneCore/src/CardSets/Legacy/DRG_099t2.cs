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
		private static void Define_DRG_099t2(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [DRG_099t2] Reanimation (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Summon an 8/8 Dragon with <b>Taunt</b>.
			// --------------------------------------------------------
			// GameTag:
			// - 1200 = 1
			// --------------------------------------------------------
			cards.Add("DRG_099t2", new CardDef(new Power
			{
				// TODO [DRG_099t2] Reanimation && Test: Reanimation_DRG_099t2
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
