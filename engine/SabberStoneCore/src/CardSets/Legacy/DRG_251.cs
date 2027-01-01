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
		private static void Define_DRG_251(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [DRG_251] Clear the Way - COST:1
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Sidequest:</b> Summon
			//       3 <b>Rush</b> minions.
			//       <b>Reward:</b> Summon a
			//       4/4 Gryphon with <b>Rush</b>.
			// --------------------------------------------------------
			// GameTag:
			// - QUEST_PROGRESS_TOTAL = 3
			// - SIDEQUEST = 1
			// --------------------------------------------------------
			// RefTag:
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DRG_251", new CardDef(new Power
			{
				// TODO [DRG_251] Clear the Way && Test: Clear the Way_DRG_251
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
