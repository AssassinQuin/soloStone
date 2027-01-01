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
		private static void Define_DRG_106(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [DRG_106] Arcane Breath - COST:1
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal $2 damage to a minion. If you're holding a Dragon, <b>Discover</b> a spell. @spelldmg
			// --------------------------------------------------------
			// GameTag:
			// - DISCOVER = 1
			// - USE_DISCOVER_VISUALS = 1
			// --------------------------------------------------------
			cards.Add("DRG_106", new CardDef(new Power
			{
				// TODO [DRG_106] Arcane Breath && Test: Arcane Breath_DRG_106
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
