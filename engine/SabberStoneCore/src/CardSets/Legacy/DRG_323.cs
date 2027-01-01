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
		private static void Define_DRG_323(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [DRG_323] Learn Draconic - COST:1
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: [x]<b>Sidequest:</b> Spend
			//       8 Mana on spells.
			//       <b>Reward:</b> Summon a
			//       6/6 Dragon.
			// --------------------------------------------------------
			// GameTag:
			// - QUEST_PROGRESS_TOTAL = 8
			// - QUEST_REWARD_DATABASE_ID = 55282
			// - SIDEQUEST = 1
			// --------------------------------------------------------
			cards.Add("DRG_323", new CardDef(new Power
			{
				// TODO [DRG_323] Learn Draconic && Test: Learn Draconic_DRG_323
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
