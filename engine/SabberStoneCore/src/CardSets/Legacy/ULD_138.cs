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
		private static void Define_ULD_138(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [ULD_138] Anubisath Defender - COST:5 [ATK:3/HP:5]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Taunt</b>. Costs (0) if you've cast a spell that costs (5) or more this turn.
			// --------------------------------------------------------
			// GameTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("ULD_138", new CardDef(new Power
			{
				// TODO [ULD_138] Anubisath Defender && Test: Anubisath Defender_ULD_138
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
