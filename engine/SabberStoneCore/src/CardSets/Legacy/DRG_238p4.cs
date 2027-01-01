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
		private static void Define_DRG_238p4(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ HERO_POWER - SHAMAN
			// [DRG_238p4] Galakrond's Fury (*) - COST:2
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Summon a 2/1 Elemental with <b>Rush</b>.
			// --------------------------------------------------------
			// RefTag:
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DRG_238p4", new CardDef(new Power
			{
				// TODO [DRG_238p4] Galakrond's Fury && Test: Galakrond's Fury_DRG_238p4
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
