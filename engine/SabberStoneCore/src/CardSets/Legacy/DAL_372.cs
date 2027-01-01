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
		private static void Define_DAL_372(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [DAL_372] Arcane Fletcher - COST:4 [ATK:3/HP:3]
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]Whenever you play a
			//       1-Cost minion, draw a
			//       spell from your deck.
			// --------------------------------------------------------
			cards.Add("DAL_372", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.PLAY_MINION)
					.SetTask(ComplexTask.Create(
						new IncludeTask(EntityType.DECK),
						new FilterStackTask(SelfCondition.IsSpell),
						new RandomTask(1, EntityType.STACK),
						new DrawStackTask()))
					.SetSource(TriggerSource.FRIENDLY)
					.SetCondition(SelfCondition.IsCost(1))
					.GetTrigger()
			}));
		}
	}
}
