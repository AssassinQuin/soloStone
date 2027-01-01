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
		private static void Define_ULD_290(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_290] History Buff - COST:3 [ATK:3/HP:4]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: Whenever you play a minion, give a random minion in your hand +1/+1.
			// --------------------------------------------------------
			cards.Add("ULD_290", new CardDef(new Power
			{
				// TODO [ULD_290] History Buff && Test: History Buff_ULD_290
				InfoCardId = "ULD_290e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
