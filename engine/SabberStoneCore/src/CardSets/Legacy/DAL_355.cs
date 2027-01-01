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
		private static void Define_DAL_355(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [DAL_355] Lifeweaver - COST:3 [ATK:2/HP:5]
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: Whenever you restore Health, add a random Druid spell to your hand.
			// --------------------------------------------------------
			cards.Add("DAL_355", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.HEAL)
					.SetTask(ComplexTask.Create(
						new RandomCardTask(CardType.SPELL, CardClass.DRUID),
						new AddStackTo(EntityType.HAND)))
					.SetCondition(SelfCondition.IsEventSourceFriendly)
					.GetTrigger()
			}));
		}
	}
}
