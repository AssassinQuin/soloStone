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
		private static void Define_DRG_301(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [DRG_301] Whispers of EVIL - COST:0
			// - Fac: neutral, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: Add a <b>Lackey</b> to your_hand.
			// --------------------------------------------------------
			// RefTag:
			// - MARK_OF_EVIL = 1
			// --------------------------------------------------------
			cards.Add("DRG_301", new CardDef(new Power
			{
				// TODO [DRG_301] Whispers of EVIL && Test: Whispers of EVIL_DRG_301
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
