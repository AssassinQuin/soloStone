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
		private static void Define_DRG_258(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - PALADIN
			// [DRG_258] Sanctuary - COST:2
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Sidequest:</b> Take no
			//       damage for a turn.
			//       <b>Reward:</b> Summon a 3/6
			//       minion with <b>Taunt</b>.
			// --------------------------------------------------------
			// GameTag:
			// - QUEST_PROGRESS_TOTAL = 1
			// - QUEST_REWARD_DATABASE_ID = 57723
			// - SIDEQUEST = 1
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("DRG_258", new CardDef(new Power
			{
				// TODO [DRG_258] Sanctuary && Test: Sanctuary_DRG_258
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
