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
		private static void Define_ULD_180(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_180] Sunstruck Henchman - COST:4 [ATK:6/HP:5]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: At the start of your turn, this has a 50% chance to_fall asleep.
			// --------------------------------------------------------
			cards.Add("ULD_180", new CardDef(new Power
			{
				// TODO [ULD_180] Sunstruck Henchman && Test: Sunstruck Henchman_ULD_180
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
