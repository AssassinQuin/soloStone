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
		private static void Define_DRG_253(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [DRG_253] Dwarven Sharpshooter - COST:1 [ATK:1/HP:3]
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: Your Hero Power can target_minions.
			// --------------------------------------------------------
			cards.Add("DRG_253", new CardDef(new Power
			{
				// TODO [DRG_253] Dwarven Sharpshooter && Test: Dwarven Sharpshooter_DRG_253
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
