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
		private static void Define_DAL_751(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_751] Mad Summoner - COST:6 [ATK:4/HP:4]
			// - Race: demon, Fac: alliance, Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Fill each player's
			//       board with 1/1 Imps.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DAL_751", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new CountTask(Zone.PLAY, true, false),
					new SummonNumberTask("DAL_751t", false),
					new CountTask(Zone.PLAY, true, true),
					new SummonNumberTask("DAL_751t", true))
			}));
		}
	}
}
