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
		private static void Define_DAL_720(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- WEAPON - ROGUE
			// [DAL_720] Waggle Pick - COST:4 [ATK:4/HP:0]
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Deathrattle:</b> Return
			//       a random friendly
			//       minion to your hand.
			//       It costs (2) less.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DAL_720", new CardDef(new Power
			{
				DeathrattleTask = ComplexTask.Create(
					new RandomTask(1, EntityType.MINIONS),
					new ReturnHandTask(EntityType.STACK),
					new ApplyEffectTask(EntityType.STACK, Effects.ReduceCost(2)))
			}));
		}
	}
}
