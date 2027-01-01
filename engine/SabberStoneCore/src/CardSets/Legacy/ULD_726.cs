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
		private static void Define_ULD_726(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [ULD_726] Ancient Mysteries - COST:2
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: Draw a <b>Secret</b> from your deck. It costs (0).
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("ULD_726", new CardDef(new Power
			{
				// TODO [ULD_726] Ancient Mysteries && Test: Ancient Mysteries_ULD_726
				InfoCardId = "ULD_726e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
