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
		private static void Define_ULD_133(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [ULD_133] Crystal Merchant - COST:2 [ATK:1/HP:4]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: If you have any unspent Mana at the end of your turn, draw a card.
			// --------------------------------------------------------
			cards.Add("ULD_133", new CardDef(new Power
			{
				// TODO [ULD_133] Crystal Merchant && Test: Crystal Merchant_ULD_133
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
