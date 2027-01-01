using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DalaranCardsGen
	{
		private static void Define_DAL_431t(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DAL_431t] Drustvar Horror (*) - COST:5 [ATK:5/HP:5]
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Cast {0} and {1}.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("DAL_431t", new CardDef(new Power
			{
				// TODO [DAL_431t] Drustvar Horror && Test: Drustvar Horror_DAL_431t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
