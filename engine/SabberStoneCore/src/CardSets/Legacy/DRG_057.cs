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
		private static void Define_DRG_057(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_057] Hot Air Balloon - COST:1 [ATK:1/HP:2]
			// - Race: mechanical, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: At the start of your turn, gain +1 Health.
			// --------------------------------------------------------
			cards.Add("DRG_057", new CardDef(new Power
			{
				// TODO [DRG_057] Hot Air Balloon && Test: Hot Air Balloon_DRG_057
				InfoCardId = "DRG_057e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
