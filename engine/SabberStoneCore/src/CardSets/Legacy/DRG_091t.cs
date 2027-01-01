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
		private static void Define_DRG_091t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_091t] Tentacle (*) - COST:1 [ATK:1/HP:1]
			// - Set: dragons,
			// --------------------------------------------------------
			cards.Add("DRG_091t", new CardDef(new Power
			{
				// TODO [DRG_091t] Tentacle && Test: Tentacle_DRG_091t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
