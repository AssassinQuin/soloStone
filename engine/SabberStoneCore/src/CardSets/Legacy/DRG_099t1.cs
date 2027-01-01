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
		private static void Define_DRG_099t1(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [DRG_099t1] Decimation (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Deal 5 damage to the enemy hero. Restore 5 Health to your hero.
			// --------------------------------------------------------
			// GameTag:
			// - ImmuneToSpellpower = 1
			// - 1200 = 1
			// --------------------------------------------------------
			cards.Add("DRG_099t1", new CardDef(new Power
			{
				// TODO [DRG_099t1] Decimation && Test: Decimation_DRG_099t1
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
