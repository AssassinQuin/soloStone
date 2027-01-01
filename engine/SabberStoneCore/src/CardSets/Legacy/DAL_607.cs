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
		private static void Define_DAL_607(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DAL_607] Fel Lord Betrug - COST:8 [ATK:5/HP:7]
			// - Race: demon, Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]Whenever you draw a
			//       minion, summon a copy
			//        with <b>Rush</b> that dies at
			//       end of turn.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			// RefTag:
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DAL_607", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.DRAW)
					.SetTask(ComplexTask.Create(
						new CopyTask(EntityType.TARGET, Zone.PLAY, addToStack: true),
						new AddEnchantmentTask("DAL_607e", EntityType.STACK)))
					.SetCondition(SelfCondition.IsMinion)
			}));
		}
	}
}
