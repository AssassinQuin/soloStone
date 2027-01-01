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
		private static void Define_DAL_773(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_773] Magic Carpet - COST:3 [ATK:1/HP:6]
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: After you play a 1-Cost minion, give it +1 Attack and <b>Rush</b>.
			// --------------------------------------------------------
			// RefTag:
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DAL_773", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.AFTER_PLAY_MINION)
					.SetTask(new AddEnchantmentTask("DAL_773e", EntityType.TARGET))
					.SetCondition(SelfCondition.IsTagValue(GameTag.TAG_LAST_KNOWN_COST_IN_HAND, 1))
					.SetSource(TriggerSource.FRIENDLY)
			}));
		}
	}
}
