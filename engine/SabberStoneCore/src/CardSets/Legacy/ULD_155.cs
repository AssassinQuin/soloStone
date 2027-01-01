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
		private static void Define_ULD_155(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [ULD_155] Unseal the Vault - COST:1
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Quest:</b> Summon 20_minions.
			//       <b>Reward:</b> Ramkahen Roar.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - QUEST = 1
			// - QUEST_PROGRESS_TOTAL = 20
			// - 676 = 1
			// - 839 = 1
			// - QUEST_REWARD_DATABASE_ID = 53925
			// --------------------------------------------------------
			cards.Add("ULD_155", new CardDef(new Power
			{
				// TODO [ULD_155] Unseal the Vault && Test: Unseal the Vault_ULD_155
				InfoCardId = "ULD_155e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
