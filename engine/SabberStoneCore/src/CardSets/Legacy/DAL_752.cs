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
		private static void Define_DAL_752(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_752] Jepetto Joybuzz - COST:8 [ATK:6/HP:6]
			// - Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Draw 2 minions from your deck. Set their Attack, Health, and Cost to 1.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DAL_752", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new DrawMinionTask(false, 2, true),
					new AddEnchantmentTask("DAL_752e", EntityType.STACK),
					new AddEnchantmentTask("DAL_752e2", EntityType.STACK))
			}));
		}
	}
}
