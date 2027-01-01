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
		private static void Define_DRG_034(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [DRG_034] Stowaway - COST:5 [ATK:4/HP:4]
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> If there are cards
			//       in your deck that didn't start
			//       there, draw 2 of them.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_034", new CardDef(new Power
			{
				// TODO [DRG_034] Stowaway && Test: Stowaway_DRG_034
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
