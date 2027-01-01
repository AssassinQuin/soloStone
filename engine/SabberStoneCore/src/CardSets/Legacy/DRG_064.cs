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
		private static void Define_DRG_064(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_064] Zul'Drak Ritualist - COST:4 [ATK:3/HP:9]
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Taunt</b>
			//        <b>Battlecry:</b> Summon three
			//       random 1-Cost minions
			//       for your opponent.
			// --------------------------------------------------------
			// GameTag:
			// - TAUNT = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DRG_064", new CardDef(new Power
			{
				// TODO [DRG_064] Zul'Drak Ritualist && Test: Zul'Drak Ritualist_DRG_064
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
