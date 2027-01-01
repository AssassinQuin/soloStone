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
		private static void Define_DRG_257(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_257] Frizz Kindleroost - COST:4 [ATK:5/HP:4]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Reduce the Cost of Dragons in your deck by_(2).
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_257", new CardDef(new Power
			{
				// TODO [DRG_257] Frizz Kindleroost && Test: Frizz Kindleroost_DRG_257
				InfoCardId = "DRG_257e3",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
