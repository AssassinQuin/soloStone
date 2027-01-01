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
		private static void Define_DRG_304(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [DRG_304] Chronobreaker - COST:5 [ATK:4/HP:5]
			// - Race: dragon, Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Deathrattle:</b> If you're holding
			//       a Dragon, deal 3 damage
			//       to all enemy minions.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DRG_304", new CardDef(new Power
			{
				// TODO [DRG_304] Chronobreaker && Test: Chronobreaker_DRG_304
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
