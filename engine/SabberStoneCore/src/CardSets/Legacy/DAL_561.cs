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
		private static void Define_DAL_561(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DAL_561] Jumbo Imp - COST:10 [ATK:8/HP:8]
			// - Race: demon, Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: Costs (1) less whenever a friendly Demon dies while this is in your hand.
			// --------------------------------------------------------
			cards.Add("DAL_561", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.DEATH)
					.SetTask(new AddEnchantmentTask("DAL_561e", EntityType.SOURCE))
					.SetCondition(SelfCondition.IsRace(Race.DEMON))
					.SetSource(TriggerSource.FRIENDLY)
					.SetActivation(TriggerActivation.HAND)
			}));
		}
	}
}
