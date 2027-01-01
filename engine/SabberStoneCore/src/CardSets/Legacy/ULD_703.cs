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
	public partial class UldumCardsGen
	{
		private static void Define_ULD_703(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_703] Desert Obelisk - COST:5 [ATK:0/HP:5]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]If you control 3 of these
			//       at the end of your turn,
			//       deal 5 damage to a
			//       random enemy.
			// --------------------------------------------------------
			cards.Add("ULD_703", new CardDef(new Power
			{
				// TODO [ULD_703] Desert Obelisk && Test: Desert Obelisk_ULD_703
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
