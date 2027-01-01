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
		private static void Define_DRG_007(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- WEAPON - HUNTER
			// [DRG_007] Stormhammer - COST:3 [ATK:3/HP:0]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: Doesn't lose Durability while you control a_Dragon.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// --------------------------------------------------------
			cards.Add("DRG_007", new CardDef(new Power
			{
				// TODO [DRG_007] Stormhammer && Test: Stormhammer_DRG_007
				InfoCardId = "DRG_007e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
