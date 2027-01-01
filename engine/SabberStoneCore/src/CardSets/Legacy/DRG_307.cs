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
		private static void Define_DRG_307(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [DRG_307] Breath of the Infinite - COST:3
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal $2 damage to all minions. If you're holding a Dragon, only damage enemies. @spelldmg
			// --------------------------------------------------------
			cards.Add("DRG_307", new CardDef(new Power
			{
				// TODO [DRG_307] Breath of the Infinite && Test: Breath of the Infinite_DRG_307
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
