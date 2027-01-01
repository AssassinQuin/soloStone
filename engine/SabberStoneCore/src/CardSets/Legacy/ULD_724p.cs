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
		private static void Define_ULD_724p(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ HERO_POWER - PRIEST
			// [ULD_724p] Obelisk's Eye (*) - COST:2
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Restore #3 Health.
			//       If you target a minion, also give it +3/+3.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_TARGET_TO_PLAY = 0
			// --------------------------------------------------------
			cards.Add("ULD_724p", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_TARGET_TO_PLAY,0}}, new Power
			{
				// TODO [ULD_724p] Obelisk's Eye && Test: Obelisk's Eye_ULD_724p
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
