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
	public partial class UldumCardsGen
	{
		private static void Define_ULD_270(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [ULD_270] Sandhoof Waterbearer - COST:5 [ATK:5/HP:5]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: At the end of your turn, restore #5 Health to a damaged friendly character.
			// --------------------------------------------------------
			cards.Add("ULD_270", new CardDef(new Power
			{
				// TODO [ULD_270] Sandhoof Waterbearer && Test: Sandhoof Waterbearer_ULD_270
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
