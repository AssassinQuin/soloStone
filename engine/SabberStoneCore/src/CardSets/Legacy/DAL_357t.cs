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
		private static void Define_DAL_357t(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [DAL_357t] Spirit of Lucentbark (*) - COST:11 [ATK:0/HP:1]
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: When you restore 5 Health, awaken this minion.
			//       <i>(@ left!)</i>
			// --------------------------------------------------------
			// GameTag:
			// - TAG_SCRIPT_DATA_NUM_1 = 5
			// - HIDE_STATS = 1
			// - UNTOUCHABLE = 1
			// - SCORE_VALUE_1 = 5
			// --------------------------------------------------------
			cards.Add("DAL_357t", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.HEAL)
						.SetTask(ComplexTask.Create(
							new GetEventNumberTask(),
							new GetGameTagTask(GameTag.TAG_SCRIPT_DATA_NUM_2, EntityType.SOURCE, numberIndex: 1),
							new MathNumberIndexTask(0, 1, MathOperation.ADD),
							new NumberConditionTask(5, RelaSign.GEQ),
							new FlagTask(true, new ChangeEntityTask("DAL_357")),
							new FlagTask(false, new SetGameTagNumberTask(GameTag.TAG_SCRIPT_DATA_NUM_2, EntityType.SOURCE))))
						.SetCondition(SelfCondition.IsEventSourceFriendly)
						.GetTrigger()
			}));
		}
	}
}
