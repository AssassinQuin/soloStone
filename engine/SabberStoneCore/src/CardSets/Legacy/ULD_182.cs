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
		private static void Define_ULD_182(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_182] Spitting Camel - COST:2 [ATK:2/HP:4]
			// - Race: beast, Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: [x]At the end of your turn,
			//       __deal 1 damage to another__
			//       random friendly minion.
			// --------------------------------------------------------
			cards.Add("ULD_182", new CardDef(new Power
			{
				// TODO [ULD_182] Spitting Camel && Test: Spitting Camel_ULD_182
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
