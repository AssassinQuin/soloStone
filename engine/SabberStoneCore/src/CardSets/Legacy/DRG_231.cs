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
		private static void Define_DRG_231(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [DRG_231] Lightforged Crusader - COST:7 [ATK:7/HP:7]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> If your deck
			//       has no Neutral cards,
			//       add 5 random Paladin
			//       cards to your hand.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_231", new CardDef(new Power
			{
				// TODO [DRG_231] Lightforged Crusader && Test: Lightforged Crusader_DRG_231
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
