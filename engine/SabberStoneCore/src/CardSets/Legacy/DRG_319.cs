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
		private static void Define_DRG_319(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [DRG_319] Goru the Mightree - COST:7 [ATK:5/HP:10]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Taunt</b>
			//       <b>Battlecry:</b> For the rest of
			//       the game, your Treants
			//       have +1/+1.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - TAUNT = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_319", new CardDef(new Power
			{
				// TODO [DRG_319] Goru the Mightree && Test: Goru the Mightree_DRG_319
				InfoCardId = "DRG_319e4",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
