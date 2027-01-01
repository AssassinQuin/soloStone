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
		private static void Define_ULD_155p(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ HERO_POWER - HUNTER
			// [ULD_155p] Ramkahen Roar (*) - COST:2
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Give your minions +2_Attack.
			// --------------------------------------------------------
			cards.Add("ULD_155p", new CardDef(new Power
			{
				// TODO [ULD_155p] Ramkahen Roar && Test: Ramkahen Roar_ULD_155p
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
