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
		private static void Define_DRG_314(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DRG_314] Aeroponics - COST:5
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: Draw 2 cards.
			//       Costs (2) less for each Treant you control.
			// --------------------------------------------------------
			cards.Add("DRG_314", new CardDef(new Power
			{
				// TODO [DRG_314] Aeroponics && Test: Aeroponics_DRG_314
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
