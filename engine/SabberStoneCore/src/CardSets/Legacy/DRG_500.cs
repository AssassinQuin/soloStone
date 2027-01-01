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
		private static void Define_DRG_500(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [DRG_500] Molten Breath - COST:4
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]Deal $5 damage to a
			//       minion. If you're holding
			//       a Dragon, gain 5 Armor. @spelldmg
			// --------------------------------------------------------
			cards.Add("DRG_500", new CardDef(new Power
			{
				// TODO [DRG_500] Molten Breath && Test: Molten Breath_DRG_500
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
