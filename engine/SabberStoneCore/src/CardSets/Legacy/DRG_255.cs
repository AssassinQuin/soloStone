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
		private static void Define_DRG_255(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [DRG_255] Toxic Reinforcements - COST:1
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Sidequest:</b> Use your Hero
			//       Power three times.
			//       <b>Reward:</b> Summon three
			//       1/1 Leper Gnomes.
			// --------------------------------------------------------
			// GameTag:
			// - QUEST_PROGRESS_TOTAL = 3
			// - QUEST_REWARD_DATABASE_ID = 41127
			// - SIDEQUEST = 1
			// --------------------------------------------------------
			cards.Add("DRG_255", new CardDef(new Power
			{
				// TODO [DRG_255] Toxic Reinforcements && Test: Toxic Reinforcements_DRG_255
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
