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
		private static void Define_ULD_161(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [ULD_161] Neferset Thrasher - COST:3 [ATK:4/HP:5]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: Whenever this attacks, deal 3 damage to your_hero.
			// --------------------------------------------------------
			cards.Add("ULD_161", new CardDef(new Power
			{
				// TODO [ULD_161] Neferset Thrasher && Test: Neferset Thrasher_ULD_161
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
