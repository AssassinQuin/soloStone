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
		private static void Define_DAL_731(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - PALADIN
			// [DAL_731] Duel! - COST:5
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: Summon a minion from each player's deck.
			//       They fight!
			// --------------------------------------------------------
			cards.Add("DAL_731", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_BOARD_NOT_COMPLETELY_FULL,0}}, new Power
			{
				// TODO [DAL_731] Duel! && Test: Duel!_DAL_731
				//PowerTask = null,
				//Trigger = null,

			}));
		}
	}
}
