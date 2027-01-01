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
		private static void Define_DAL_049(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DAL_049] Underbelly Angler - COST:2 [ATK:2/HP:3]
			// - Race: murloc, Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: After you play a Murloc, add a random Murloc to your hand.
			// --------------------------------------------------------
			cards.Add("DAL_049", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.AFTER_PLAY_MINION)
					.SetTask(ComplexTask.Create(
						new RandomCardTask(CardType.MINION, CardClass.INVALID, Race.MURLOC),
						new AddStackTo(EntityType.HAND)))
					.SetCondition(SelfCondition.IsRace(Race.MURLOC))
			}));
		}
	}
}
