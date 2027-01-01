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
		private static void Define_ULD_326p(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------- HERO_POWER - ROGUE
			// [ULD_326p] Ancient Blades (*) - COST:2
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: [x]<b>Hero Power</b>
			//       Equip a 3/2 Blade with
			//        <b>Immune</b> while attacking.
			// --------------------------------------------------------
			// RefTag:
			// - IMMUNE = 1
			// --------------------------------------------------------
			cards.Add("ULD_326p", new CardDef(new Power
			{
				// TODO [ULD_326p] Ancient Blades && Test: Ancient Blades_ULD_326p
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
