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
		private static void Define_DRG_205(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [DRG_205] Nether Breath - COST:2
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal $2 damage.
			//       If you're holding a Dragon, deal $4 damage with <b>Lifesteal</b> instead. @spelldmg
			// --------------------------------------------------------
			// RefTag:
			// - LIFESTEAL = 1
			// --------------------------------------------------------
			cards.Add("DRG_205", new CardDef(new Power
			{
				// TODO [DRG_205] Nether Breath && Test: Nether Breath_DRG_205
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
