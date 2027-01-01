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
		private static void Define_ULD_145(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [ULD_145] Brazen Zealot - COST:1 [ATK:2/HP:1]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: Whenever you summon a minion, gain +1 Attack.
			// --------------------------------------------------------
			cards.Add("ULD_145", new CardDef(new Power
			{
				// TODO [ULD_145] Brazen Zealot && Test: Brazen Zealot_ULD_145
				InfoCardId = "ULD_145e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
