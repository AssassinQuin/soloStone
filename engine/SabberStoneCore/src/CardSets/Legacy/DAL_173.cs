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
		private static void Define_DAL_173(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [DAL_173] Darkest Hour - COST:6
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: Destroy all friendly minions. For each one, summon a random minion from your deck.
			// --------------------------------------------------------
			cards.Add("DAL_173", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.MINIONS),
					new CountTask(EntityType.STACK),
					new DestroyTask(EntityType.STACK, true),
					new EnqueueNumberTask(ComplexTask.Create(
							new IncludeTask(EntityType.DECK),
							new FilterStackTask(SelfCondition.IsMinion),
							new RandomTask(1, EntityType.STACK),
							new SummonStackTask(true))))
			}));
		}
	}
}
