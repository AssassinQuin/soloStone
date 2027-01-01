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
		private static void Define_DRG_099t4(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [DRG_099t4] Annihilation (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Deal 5 damage to all other minions.
			// --------------------------------------------------------
			// GameTag:
			// - ImmuneToSpellpower = 1
			// - 1200 = 1
			// --------------------------------------------------------
			cards.Add("DRG_099t4", new CardDef(new Power
			{
				// TODO [DRG_099t4] Annihilation && Test: Annihilation_DRG_099t4
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
