using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_023(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [DRG_023] Skybarge - COST:3 [ATK:2/HP:5]
			// - Race: mechanical, Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]After you summon a
			//       Pirate, deal 2 damage
			//       to a random enemy.
			// --------------------------------------------------------
			cards.Add("DRG_023", new CardDef(new Power
			{
				// TODO [DRG_023] Skybarge && Test: Skybarge_DRG_023
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
