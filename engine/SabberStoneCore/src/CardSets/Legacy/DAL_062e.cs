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
		private static void Define_DAL_062e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - WARRIOR
			// [DAL_062e] Sweeping Strikes (*) - COST:0
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: Damages minions adjacent to defender.
			// --------------------------------------------------------
			cards.Add("DAL_062e", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.AFTER_ATTACK)
					.SetTask(ComplexTask.Create(
						new IncludeAdjacentTask(EntityType.EVENT_TARGET),
						new GetGameTagTask(GameTag.ATK, EntityType.TARGET),
						new DamageNumberTask(EntityType.STACK)))
					.SetSource(TriggerSource.ENCHANTMENT_TARGET)
					.SetCondition(SelfCondition.IsEventTargetIs(CardType.MINION))
			}));
		}
	}
}
