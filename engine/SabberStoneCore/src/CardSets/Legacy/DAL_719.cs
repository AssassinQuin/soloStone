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
		private static void Define_DAL_719(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [DAL_719] Tak Nozwhisker - COST:7 [ATK:6/HP:6]
			// - Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]Whenever you shuffle a
			//       card into your deck, add
			//       a copy to your hand.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DAL_719", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.SHUFFLE_INTO_DECK)
					.SetTask(new CopyTask(EntityType.TARGET, Zone.HAND))
			}));
		}
	}
}
