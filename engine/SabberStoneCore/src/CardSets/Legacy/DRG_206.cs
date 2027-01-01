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
		private static void Define_DRG_206(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [DRG_206] Rain of Fire - COST:1
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: Deal $1 damage to all_characters. @spelldmg
			// --------------------------------------------------------
			cards.Add("DRG_206", new CardDef(new Power
			{
				// TODO [DRG_206] Rain of Fire && Test: Rain of Fire_DRG_206
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
