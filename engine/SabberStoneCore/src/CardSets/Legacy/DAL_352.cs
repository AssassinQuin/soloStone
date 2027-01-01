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
		private static void Define_DAL_352(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DAL_352] Crystalsong Portal - COST:2
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Discover</b> a Druid minion. If your hand has no minions, keep all 3.
			// --------------------------------------------------------
			// RefTag:
			// - DISCOVER = 1
			// --------------------------------------------------------
			cards.Add("DAL_352", new CardDef(new Power
			{
				PowerTask = ComplexTask.Conditional(SelfCondition.HasMinionInHand,
					new DiscoverTask(CardType.MINION, CardClass.DRUID),
					new DiscoverTask(CardType.MINION, CardClass.DRUID, keepAllCondition: c => true))
			}));
		}
	}
}
