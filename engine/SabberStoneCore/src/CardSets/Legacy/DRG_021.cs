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
		private static void Define_DRG_021(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - WARRIOR
			// [DRG_021] Ritual Chopper - COST:2 [ATK:1/HP:0]
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> <b>Invoke</b> Galakrond.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - BATTLECRY = 1
			// - 676 = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_021", new CardDef(new Power
			{
				// TODO [DRG_021] Ritual Chopper && Test: Ritual Chopper_DRG_021
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
