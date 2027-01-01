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
		private static void Define_ULD_724(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [ULD_724] Activate the Obelisk - COST:1
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Quest:</b> Restore 15_Health.
			//       <b>Reward:</b> Obelisk's Eye.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - QUEST = 1
			// - QUEST_PROGRESS_TOTAL = 15
			// - 676 = 1
			// - 839 = 1
			// - QUEST_REWARD_DATABASE_ID = 54750
			// --------------------------------------------------------
			cards.Add("ULD_724", new CardDef(new Power
			{
				// TODO [ULD_724] Activate the Obelisk && Test: Activate the Obelisk_ULD_724
				InfoCardId = "ULD_724e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
