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
		private static void Define_DAL_558(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_558] Archmage Vargoth - COST:4 [ATK:2/HP:6]
			// - Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]At the end of your turn, cast
			//       a spell you've cast this turn
			//       <i>(targets are random)</i>.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DAL_558", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.TURN_END)
					.SetTask(SpecificTask.ArchmageVargoth)
			}));
		}
	}
}
