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
		private static void Define_ULD_272(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [ULD_272] Holy Ripple - COST:2
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal $1 damage to all enemies. Restore #1_Health to all friendly characters. @spelldmg
			// --------------------------------------------------------
			cards.Add("ULD_272", new CardDef(new Power
			{
				// TODO [ULD_272] Holy Ripple && Test: Holy Ripple_ULD_272
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
