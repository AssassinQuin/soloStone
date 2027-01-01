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
		private static void Define_ULD_285(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- WEAPON - ROGUE
			// [ULD_285] Hooked Scimitar - COST:3 [ATK:2/HP:0]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: [x]<b>Combo:</b> Gain +2 Attack.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - COMBO = 1
			// --------------------------------------------------------
			cards.Add("ULD_285", new CardDef(new Power
			{
				// TODO [ULD_285] Hooked Scimitar && Test: Hooked Scimitar_ULD_285
				InfoCardId = "ULD_285e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
