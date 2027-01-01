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
		private static void Define_DRG_249(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [DRG_249] Awaken! - COST:3
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Invoke</b> Galakrond. Deal_$1 damage to all_minions. @spelldmg
			// --------------------------------------------------------
			// GameTag:
			// - 676 = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_249", new CardDef(new Power
			{
				// TODO [DRG_249] Awaken! && Test: Awaken!_DRG_249
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
