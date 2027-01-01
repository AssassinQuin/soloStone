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
		private static void Define_DRG_311t(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [DRG_311t] Treant (*) - COST:2 [ATK:2/HP:2]
			// - Fac: neutral, Set: dragons,
			// --------------------------------------------------------
			cards.Add("DRG_311t", new CardDef(new Power
			{
				// TODO [DRG_311t] Treant && Test: Treant_DRG_311t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
