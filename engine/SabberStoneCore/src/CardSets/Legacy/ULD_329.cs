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
		private static void Define_ULD_329(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [ULD_329] Dune Sculptor - COST:3 [ATK:3/HP:3]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]After you cast a spell,
			//       add a random Mage
			//       minion to your hand.
			// --------------------------------------------------------
			cards.Add("ULD_329", new CardDef(new Power
			{
				// TODO [ULD_329] Dune Sculptor && Test: Dune Sculptor_ULD_329
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
