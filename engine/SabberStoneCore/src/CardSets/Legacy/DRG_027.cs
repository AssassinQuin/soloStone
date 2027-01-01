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
		private static void Define_DRG_027(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [DRG_027] Umbral Skulker - COST:4 [ATK:3/HP:3]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> If you've <b>Invoked</b>
			//       twice, add 3 Coins to
			//       your hand.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - 676 = 1
			// --------------------------------------------------------
			// RefTag:
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_027", new CardDef(new Power
			{
				// TODO [DRG_027] Umbral Skulker && Test: Umbral Skulker_DRG_027
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
