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
		private static void Define_DAL_182(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DAL_182] Magic Dart Frog - COST:2 [ATK:1/HP:3]
			// - Race: beast, Set: dalaran, Rarity: common
			// --------------------------------------------------------
			// Text: After you cast a spell, deal 1 damage to a random enemy minion.
			// --------------------------------------------------------
			cards.Add("DAL_182", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.AFTER_CAST)
					.SetTask(ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1))
					.SetSource(TriggerSource.FRIENDLY)
			}));
		}
	}
}
