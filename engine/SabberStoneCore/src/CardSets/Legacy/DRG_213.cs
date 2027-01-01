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
		private static void Define_DRG_213(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_213] Twin Tyrant - COST:8 [ATK:4/HP:10]
			// - Race: dragon, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Deal 4 damage to two random enemy minions.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_213", new CardDef(new Power
			{
				// TODO [DRG_213] Twin Tyrant && Test: Twin Tyrant_DRG_213
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
