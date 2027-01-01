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
		private static void Define_DAL_566(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_566] Eccentric Scribe - COST:6 [ATK:6/HP:4]
			// - Set: dalaran, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Summon
			//       four 1/1 Vengeful Scrolls.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DAL_566", new CardDef(new Power
			{
				DeathrattleTask = new SummonTask("DAL_566t", 4, SummonSide.DEATHRATTLE)
			}));
		}
	}
}
