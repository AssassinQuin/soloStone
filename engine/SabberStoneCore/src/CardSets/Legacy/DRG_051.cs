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
		private static void Define_DRG_051(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DRG_051] Strength in Numbers - COST:1
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Sidequest:</b> Spend 10 Mana on minions.
			//       <b>Reward:</b> Summon a minion from your deck.
			// --------------------------------------------------------
			// GameTag:
			// - QUEST_PROGRESS_TOTAL = 10
			// - SIDEQUEST = 1
			// --------------------------------------------------------
			cards.Add("DRG_051", new CardDef(new Power
			{
				// TODO [DRG_051] Strength in Numbers && Test: Strength in Numbers_DRG_051
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
