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
		private static void Define_ULD_715(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [ULD_715] Plague of Madness - COST:1
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: Each player equips
			//       a 2/2 Knife with <b>Poisonous</b>.
			// --------------------------------------------------------
			// GameTag:
			// - 858 = 2451
			// --------------------------------------------------------
			// RefTag:
			// - POISONOUS = 1
			// --------------------------------------------------------
			cards.Add("ULD_715", new CardDef(new Power
			{
				// TODO [ULD_715] Plague of Madness && Test: Plague of Madness_ULD_715
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
