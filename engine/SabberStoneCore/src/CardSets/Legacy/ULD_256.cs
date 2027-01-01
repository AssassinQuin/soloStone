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
		private static void Define_ULD_256(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [ULD_256] Into the Fray - COST:1
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: Give all <b>Taunt</b> minions in your hand +2/+2.
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("ULD_256", new CardDef(new Power
			{
				// TODO [ULD_256] Into the Fray && Test: Into the Fray_ULD_256
				InfoCardId = "ULD_256e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
