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
		private static void Define_ULD_413(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- WEAPON - SHAMAN
			// [ULD_413] Splitting Axe - COST:4 [ATK:3/HP:0]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Summon copies of your Totems.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ULD_413", new CardDef(new Power
			{
				// TODO [ULD_413] Splitting Axe && Test: Splitting Axe_ULD_413
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
