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
		private static void Define_DRG_224t(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DRG_224t] Storm Egg (*) - COST:1 [ATK:0/HP:3]
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: At the start of your turn, transform into a 4/4_Storm_Drake with <b>Rush</b>.
			// --------------------------------------------------------
			// RefTag:
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DRG_224t", new CardDef(new Power
			{
				// TODO [DRG_224t] Storm Egg && Test: Storm Egg_DRG_224t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
