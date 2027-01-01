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
		private static void Define_ULD_705t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_705t] Highkeeper Ra (*) - COST:10 [ATK:20/HP:20]
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: At the end of your turn, deal 20 damage to all_enemies.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("ULD_705t", new CardDef(new Power
			{
				// TODO [ULD_705t] Highkeeper Ra && Test: Highkeeper Ra_ULD_705t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
