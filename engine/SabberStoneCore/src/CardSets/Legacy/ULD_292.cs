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
		private static void Define_ULD_292(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [ULD_292] Oasis Surger - COST:5 [ATK:3/HP:3]
			// - Race: elemental, Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Rush</b>
			//       <b>Choose One -</b> Gain +2/+2; or Summon a copy of this minion.
			// --------------------------------------------------------
			// GameTag:
			// - CHOOSE_ONE = 1
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("ULD_292", new CardDef(new Power
			{
				// TODO [ULD_292] Oasis Surger && Test: Oasis Surger_ULD_292
				InfoCardId = "ULD_292ae",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
