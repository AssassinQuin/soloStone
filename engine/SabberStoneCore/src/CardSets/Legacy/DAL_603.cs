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
		private static void Define_DAL_603(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DAL_603] Mana Cyclone - COST:2 [ATK:2/HP:2]
			// - Race: elemental, Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> For each spell
			//       you've cast this turn, add
			//       a random Mage spell
			//       to your hand.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DAL_603", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new FuncNumberTask(p =>
					{
						int count = 0;
						foreach (Card card in p.Controller.CardsPlayedThisTurn)
							if (card.Type == CardType.SPELL)
								count++;
						return count;
					}),
					new EnqueueNumberTask(ComplexTask.AddRandomMageSpellToHand))
			}));
		}
	}
}
