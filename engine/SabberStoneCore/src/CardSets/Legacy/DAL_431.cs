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
		private static void Define_DAL_431(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DAL_431] Swampqueen Hagatha - COST:7 [ATK:5/HP:5]
			// - Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Add a 5/5
			//       Horror to your hand. Teach
			//       it two Shaman spells.
			// --------------------------------------------------------
			// Entourage: DAL_431t
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DAL_431", new CardDef(new[] {"DAL_431t"}, new Power
			{
				// TODO [DAL_431] Swampqueen Hagatha && Test: Swampqueen Hagatha_DAL_431
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
