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
		private static void Define_ULD_140(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [ULD_140] Supreme Archaeology - COST:1
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Quest:</b> Draw 20 cards.
			//       <b>Reward:</b> Tome of Origination.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - QUEST = 1
			// - QUEST_PROGRESS_TOTAL = 20
			// - 676 = 1
			// - 839 = 1
			// - QUEST_REWARD_DATABASE_ID = 53740
			// --------------------------------------------------------
			cards.Add("ULD_140", new CardDef(new Power
			{
				// TODO [ULD_140] Supreme Archaeology && Test: Supreme Archaeology_ULD_140
				InfoCardId = "ULD_140e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
