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
		private static void Define_DRG_248(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [DRG_248] Invocation of Frost - COST:1
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Freeze</b> an enemy.
			//       <b>Invoke</b> Galakrond.
			// --------------------------------------------------------
			// GameTag:
			// - 676 = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			// RefTag:
			// - FREEZE = 1
			// --------------------------------------------------------
			cards.Add("DRG_248", new CardDef(new Power
			{
				// TODO [DRG_248] Invocation of Frost && Test: Invocation of Frost_DRG_248
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
