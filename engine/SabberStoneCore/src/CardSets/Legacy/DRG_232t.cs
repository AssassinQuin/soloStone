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
		private static void Define_DRG_232t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - PALADIN
			// [DRG_232t] Truesilver Champion (*) - COST:4 [ATK:4/HP:0]
			// - Fac: neutral, Set: dragons, Rarity: free
			// --------------------------------------------------------
			// Text: Whenever your hero attacks, restore #2_Health to it.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// --------------------------------------------------------
			cards.Add("DRG_232t", new CardDef(new Power
			{
				// TODO [DRG_232t] Truesilver Champion && Test: Truesilver Champion_DRG_232t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
