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
		private static void Define_DRG_306(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [DRG_306] Envoy of Lazul - COST:2 [ATK:2/HP:2]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Look at 3 cards.
			//       Guess which one is in
			//       your opponent's hand
			//       to get a copy of it.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_306", new CardDef(new Power
			{
				// TODO [DRG_306] Envoy of Lazul && Test: Envoy of Lazul_DRG_306
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
