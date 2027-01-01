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
		private static void Define_DAL_587(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [DAL_587] Shimmerfly - COST:1 [ATK:1/HP:1]
			// - Race: beast, Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Add a random Hunter spell to your hand.
			// --------------------------------------------------------
			// Entourage: NEW1_032, NEW1_033, NEW1_034
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DAL_587", new CardDef(new[] {"NEW1_032","NEW1_033","NEW1_034"}, new Power
			{
				DeathrattleTask = ComplexTask.Create(
					new RandomCardTask(CardType.SPELL, CardClass.HUNTER),
					new AddStackTo(EntityType.HAND))
			}));
		}
	}
}
