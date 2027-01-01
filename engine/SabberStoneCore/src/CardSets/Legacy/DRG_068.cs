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
		private static void Define_DRG_068(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_068] Living Dragonbreath - COST:3 [ATK:3/HP:4]
			// - Race: elemental, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: Your minions can't be_<b>Frozen</b>.
			// --------------------------------------------------------
			// GameTag:
			// - AURA = 1
			// --------------------------------------------------------
			// RefTag:
			// - FREEZE = 1
			// --------------------------------------------------------
			cards.Add("DRG_068", new CardDef(new Power
			{
				// TODO [DRG_068] Living Dragonbreath && Test: Living Dragonbreath_DRG_068
				InfoCardId = "DRG_068e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
