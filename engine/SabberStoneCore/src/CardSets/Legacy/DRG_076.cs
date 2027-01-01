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
		private static void Define_DRG_076(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_076] Faceless Corruptor - COST:5 [ATK:5/HP:4]
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Rush</b>. <b>Battlecry:</b> Transform
			//       one of your minions into
			//       a copy of this.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DRG_076", new CardDef(new Power
			{
				// TODO [DRG_076] Faceless Corruptor && Test: Faceless Corruptor_DRG_076
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
