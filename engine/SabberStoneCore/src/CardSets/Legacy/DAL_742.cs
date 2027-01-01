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
		private static void Define_DAL_742(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_742] Whirlwind Tempest - COST:8 [ATK:6/HP:6]
			// - Race: elemental, Fac: neutral, Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: Your minions with <b>Windfury</b> have <b>Mega-Windfury</b>.
			// --------------------------------------------------------
			// GameTag:
			// - AURA = 1
			// --------------------------------------------------------
			// RefTag:
			// - WINDFURY = 1
			// - MEGA_WINDFURY = 1
			// --------------------------------------------------------
			cards.Add("DAL_742", new CardDef(new Power
			{
				// TODO [DAL_742] Whirlwind Tempest && Test: Whirlwind Tempest_DAL_742
				InfoCardId = "DAL_742e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
