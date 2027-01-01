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
		private static void Define_ULD_231(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [ULD_231] Whirlkick Master - COST:2 [ATK:1/HP:2]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: Whenever you play a <b>Combo</b> card, add a random <b>Combo</b> card to your hand.
			// --------------------------------------------------------
			// RefTag:
			// - COMBO = 1
			// --------------------------------------------------------
			cards.Add("ULD_231", new CardDef(new Power
			{
				// TODO [ULD_231] Whirlkick Master && Test: Whirlkick Master_ULD_231
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
