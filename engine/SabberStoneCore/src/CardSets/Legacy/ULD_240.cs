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
		private static void Define_ULD_240(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [ULD_240] Arcane Flakmage - COST:2 [ATK:3/HP:2]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: After you play a <b>Secret</b>, deal 2 damage to all enemy minions.
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("ULD_240", new CardDef(new Power
			{
				// TODO [ULD_240] Arcane Flakmage && Test: Arcane Flakmage_ULD_240
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
