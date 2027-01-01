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
		private static void Define_DRG_055(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_055] Hoard Pillager - COST:4 [ATK:4/HP:2]
			// - Race: pirate, Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Equip one of your destroyed weapons.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_055", new CardDef(new Power
			{
				// TODO [DRG_055] Hoard Pillager && Test: Hoard Pillager_DRG_055
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
