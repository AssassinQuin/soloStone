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
		private static void Define_DAL_582(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_582] Portal Keeper - COST:4 [ATK:5/HP:2]
			// - Race: demon, Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Shuffle 3 Portals
			//       into your deck. When drawn,
			//       summon a 2/2 Demon
			//       with <b>Rush</b>.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DAL_582", new CardDef(new Power
			{
				PowerTask = new AddCardTo("DAL_582t", EntityType.DECK, 3)
			}));
		}
	}
}
