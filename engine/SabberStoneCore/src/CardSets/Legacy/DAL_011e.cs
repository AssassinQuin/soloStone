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
		private static void Define_DAL_011e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DAL_011e] Lazul's Curse (*) - COST:0
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: Reduced Attack.
			// --------------------------------------------------------
			cards.Add("DAL_011e", new CardDef(new Power
			{
				Enchant = new Enchant(ATK.Effect(EffectOperator.SUB, 0))
				{
					UseScriptTag = true
				},
				Trigger = TriggerBuilder.Type(TriggerType.TURN_START)
					.SetTask(RemoveEnchantmentTask.Task)
			}));
		}
	}
}
