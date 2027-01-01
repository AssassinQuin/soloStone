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
		private static void Define_DRG_078(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_078] Depth Charge - COST:1 [ATK:0/HP:5]
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: At the start of your turn, deal 5 damage to ALL_minions.
			// --------------------------------------------------------
			cards.Add("DRG_078", new CardDef(new Power
			{
				// TODO [DRG_078] Depth Charge && Test: Depth Charge_DRG_078
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
