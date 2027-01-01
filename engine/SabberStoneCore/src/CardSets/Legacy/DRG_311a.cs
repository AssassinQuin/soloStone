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
		private static void Define_DRG_311a(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DRG_311a] Spin 'em Up (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Summon a 2/2 Treant.
			// --------------------------------------------------------
			cards.Add("DRG_311a", new CardDef(new Power
			{
				// TODO [DRG_311a] Spin 'em Up && Test: Spin 'em Up_DRG_311a
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
