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
		private static void Define_DAL_602(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [DAL_602] Plot Twist - COST:2
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: Shuffle your hand
			//       into your deck.
			//       Draw that many cards.
			// --------------------------------------------------------
			cards.Add("DAL_602", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.HAND),
					new CountTask(EntityType.STACK),
					new MoveToDeck(EntityType.STACK),
					new DrawNumberTask())
			}));
		}
	}
}
