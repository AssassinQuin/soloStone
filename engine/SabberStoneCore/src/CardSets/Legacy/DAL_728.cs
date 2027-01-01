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
		private static void Define_DAL_728(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [DAL_728] Daring Escape - COST:1
			// - Set: dalaran, Rarity: common
			// --------------------------------------------------------
			// Text: Return all friendly minions to your hand.
			// --------------------------------------------------------
			cards.Add("DAL_728", new CardDef(new Power
			{
				PowerTask = new ReturnHandTask(EntityType.MINIONS)
			}));
		}
	}
}
