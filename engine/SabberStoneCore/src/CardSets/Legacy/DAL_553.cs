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
		private static void Define_DAL_553(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_553] Big Bad Archmage - COST:10 [ATK:6/HP:6]
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: At the end of your turn, summon a random
			//       6-Cost minion.
			// --------------------------------------------------------
			cards.Add("DAL_553", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.TURN_END)
					.SetTask(ComplexTask.SummonRandomMinion(GameTag.COST, 6))
			}));
		}
	}
}
