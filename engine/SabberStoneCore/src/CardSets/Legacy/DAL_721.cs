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
		private static void Define_DAL_721(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - PRIEST
			// [DAL_721] Catrina Muerte - COST:8 [ATK:6/HP:8]
			// - Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]At the end of your turn,
			//       summon a friendly minion
			//       that died this game.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DAL_721", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.TURN_END)
					.SetTask(ComplexTask.SummonRandomMinionThatDied())
			}) { Configure = card => card.ConsumesHistory = true });
		}
	}
}
