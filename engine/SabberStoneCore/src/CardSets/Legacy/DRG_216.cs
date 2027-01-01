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
		private static void Define_DRG_216(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DRG_216] Surging Tempest - COST:1 [ATK:1/HP:3]
			// - Race: elemental, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: Has +1 Attack while you_have <b>Overloaded</b> Mana Crystals.
			// --------------------------------------------------------
			// RefTag:
			// - OVERLOAD = 1
			// --------------------------------------------------------
			cards.Add("DRG_216", new CardDef(new Power
			{
				// TODO [DRG_216] Surging Tempest && Test: Surging Tempest_DRG_216
				InfoCardId = "DRG_216e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
