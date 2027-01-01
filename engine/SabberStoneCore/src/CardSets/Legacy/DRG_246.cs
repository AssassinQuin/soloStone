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
		private static void Define_DRG_246(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [DRG_246] Time Rip - COST:5
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: Destroy a minion.
			//       <b>Invoke</b> Galakrond.
			// --------------------------------------------------------
			// GameTag:
			// - 676 = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_246", new CardDef(new Power
			{
				// TODO [DRG_246] Time Rip && Test: Time Rip_DRG_246
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
