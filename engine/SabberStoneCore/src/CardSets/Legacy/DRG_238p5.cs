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
		private static void Define_DRG_238p5(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ HERO_POWER - PRIEST
			// [DRG_238p5] Galakrond's Wit (*) - COST:2
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Add a random Priest minion to your hand.
			// --------------------------------------------------------
			cards.Add("DRG_238p5", new CardDef(new Power
			{
				// TODO [DRG_238p5] Galakrond's Wit && Test: Galakrond's Wit_DRG_238p5
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
