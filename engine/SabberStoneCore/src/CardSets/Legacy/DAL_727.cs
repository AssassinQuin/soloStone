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
		private static void Define_DAL_727(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - PALADIN
			// [DAL_727] Call to Adventure - COST:3
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: Draw the lowest Cost minion from your deck. Give it +2/+2.
			// --------------------------------------------------------
			cards.Add("DAL_727", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new DrawMinionTask(true, 1, true),
					new AddEnchantmentTask("DAL_727e", EntityType.STACK))
			}));
		}
	}
}
