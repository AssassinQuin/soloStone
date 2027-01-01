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
		private static void Define_DAL_607e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DAL_607e] Fleeting Fel (*) - COST:0
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: <b>Rush</b>. Dies at end of turn.
			// --------------------------------------------------------
			cards.Add("DAL_607e", new CardDef(new Power
			{
				Enchant = new Enchant(Effects.Rush),
				Trigger = TriggerBuilder.Type(TriggerType.TURN_END)
					.SetTask(new DestroyTask(EntityType.TARGET))
			}));
		}
	}
}
