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
		private static void Define_DAL_563(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DAL_563] Eager Underling - COST:4 [ATK:2/HP:2]
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Give two random friendly minions +2/+2.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DAL_563", new CardDef(new Power
			{
				DeathrattleTask = ComplexTask.Create(
					new RandomTask(2, EntityType.MINIONS),
					new AddEnchantmentTask("DAL_563e", EntityType.STACK))
			}));
		}
	}
}
