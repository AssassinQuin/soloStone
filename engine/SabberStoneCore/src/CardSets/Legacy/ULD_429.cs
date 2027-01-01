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
		private static void Define_ULD_429(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [ULD_429] Hunter's Pack - COST:3
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: Add a random Hunter Beast, <b>Secret</b>, and weapon to your_hand.
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("ULD_429", new CardDef(new Power
			{
				// TODO [ULD_429] Hunter's Pack && Test: Hunter's Pack_ULD_429
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
