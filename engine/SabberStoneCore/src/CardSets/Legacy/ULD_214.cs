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
	public partial class UldumCardsGen
	{
		private static void Define_ULD_214(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_214] Generous Mummy - COST:3 [ATK:5/HP:4]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Reborn</b>
			//       Your opponent's cards cost (1) less.
			// --------------------------------------------------------
			// GameTag:
			// - AURA = 1
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_214", new CardDef(new Power
			{
				// TODO [ULD_214] Generous Mummy && Test: Generous Mummy_ULD_214
				InfoCardId = "ULD_214e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
