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
		private static void Define_ULD_179(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_179] Phalanx Commander - COST:5 [ATK:4/HP:5]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: Your <b>Taunt</b> minions
			//       have +2 Attack.
			// --------------------------------------------------------
			// GameTag:
			// - AURA = 1
			// - 1429 = 58385
			// - TECH_LEVEL = 3
			// - 1456 = 1
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("ULD_179", new CardDef(new Power
			{
				// TODO [ULD_179] Phalanx Commander && Test: Phalanx Commander_ULD_179
				InfoCardId = "ULD_179e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
