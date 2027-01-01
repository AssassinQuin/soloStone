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
		private static void Define_DAL_571(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - PALADIN
			// [DAL_571] Mysterious Blade - COST:2 [ATK:2/HP:0]
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> If you control a
			//       <b>Secret</b>, gain +1 Attack.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("DAL_571", new CardDef(new Power
			{
				PowerTask = ComplexTask.Conditional(SelfCondition.IsControllingSecret,
					new AddEnchantmentTask("DAL_571e", EntityType.SOURCE))
			}));
		}
	}
}
