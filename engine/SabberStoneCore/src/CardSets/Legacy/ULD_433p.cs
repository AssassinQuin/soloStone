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
		private static void Define_ULD_433p(IDictionary<string, CardDef> cards)
		{
			// -------------------------------------- HERO_POWER - MAGE
			// [ULD_433p] Ascendant Scroll (*) - COST:2
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Add a random Mage
			//       spell to your hand.
			//       It costs (2) less.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_HAND_NOT_FULL = 0
			// --------------------------------------------------------
			cards.Add("ULD_433p", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_HAND_NOT_FULL,0}}, new Power
			{
				// TODO [ULD_433p] Ascendant Scroll && Test: Ascendant Scroll_ULD_433p
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
