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
		private static void Define_DRG_308(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [DRG_308] Mindflayer Kaahrj - COST:3 [ATK:3/HP:3]
			// - Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Choose an
			//       enemy minion.
			//       <b>Deathrattle:</b> Summon a new copy of it.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DEATHRATTLE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_308", new CardDef(new Power
			{
				// TODO [DRG_308] Mindflayer Kaahrj && Test: Mindflayer Kaahrj_DRG_308
				InfoCardId = "DRG_308e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
