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
		private static void Define_ULD_171(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [ULD_171] Totemic Surge - COST:0
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: Give your Totems +2_Attack.
			// --------------------------------------------------------
			cards.Add("ULD_171", new CardDef(new Power
			{
				// TODO [ULD_171] Totemic Surge && Test: Totemic Surge_ULD_171
				InfoCardId = "ULD_171e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
