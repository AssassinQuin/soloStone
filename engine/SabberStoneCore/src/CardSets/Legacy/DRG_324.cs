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
		private static void Define_DRG_324(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [DRG_324] Elemental Allies - COST:1
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Sidequest:</b> Play an
			//       Elemental 2 turns in a row.
			//       <b>Reward:</b> Draw 3 spells
			//       from your deck.
			// --------------------------------------------------------
			// GameTag:
			// - QUEST_PROGRESS_TOTAL = 2
			// - QUEST_REWARD_DATABASE_ID = 395
			// - SIDEQUEST = 1
			// --------------------------------------------------------
			cards.Add("DRG_324", new CardDef(new Power
			{
				// TODO [DRG_324] Elemental Allies && Test: Elemental Allies_DRG_324
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
