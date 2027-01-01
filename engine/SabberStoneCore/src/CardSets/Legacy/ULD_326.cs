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
		private static void Define_ULD_326(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [ULD_326] Bazaar Burglary - COST:1
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Quest:</b> Add 4 cards from
			//       other classes to your hand.
			//       <b>Reward: </b>Ancient Blades.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - QUEST = 1
			// - QUEST_PROGRESS_TOTAL = 4
			// - 676 = 1
			// - 839 = 1
			// - QUEST_REWARD_DATABASE_ID = 54312
			// --------------------------------------------------------
			cards.Add("ULD_326", new CardDef(new Power
			{
				// TODO [ULD_326] Bazaar Burglary && Test: Bazaar Burglary_ULD_326
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
