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
		private static void Define_DAL_752e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DAL_752e] Toy-sized (*) - COST:0
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: Jepetto Joybuzz made this 1/1.
			// --------------------------------------------------------
			cards.Add("DAL_752e", new CardDef(new Power
			{
				Enchant = Enchants.Enchants.GetAutoEnchantFromText("DAL_752e")
			}));
		}
	}
}
