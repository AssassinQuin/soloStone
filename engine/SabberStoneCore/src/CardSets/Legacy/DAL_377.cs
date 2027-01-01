using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DalaranCardsGen
	{
		private static void Define_DAL_377(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [DAL_377] Nine Lives - COST:3
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Discover</b> a friendly <b>Deathrattle</b> minion that died this game. Also trigger its <b>Deathrattle</b>.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_FRIENDLY_DEATHRATTLE_MINION_DIED_THIS_GAME = 0
			// --------------------------------------------------------
			// RefTag:
			// - DEATHRATTLE = 1
			// - DISCOVER = 1
			// --------------------------------------------------------
			cards.Add("DAL_377", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_FRIENDLY_DEATHRATTLE_MINION_DIED_THIS_GAME,0}}, new Power
			{
				// TODO [DAL_377] Nine Lives && Test: Nine Lives_DAL_377
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
