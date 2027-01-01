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
		private static void Define_DRG_099(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_099] Kronx Dragonhoof - COST:6 [ATK:6/HP:6]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Draw Galakrond.
			//       If you're already Galakrond,
			//       unleash a Devastation.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// - 676 = 1
			// --------------------------------------------------------
			cards.Add("DRG_099", new CardDef(new Power
			{
				// TODO [DRG_099] Kronx Dragonhoof && Test: Kronx Dragonhoof_DRG_099
				InfoCardId = "DRG_099t3e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
