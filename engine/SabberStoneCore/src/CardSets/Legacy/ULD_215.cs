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
		private static void Define_ULD_215(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_215] Wrapped Golem - COST:7 [ATK:7/HP:5]
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Reborn</b>
			//       At the end of your turn,
			//       summon a 1/1 Scarab
			//       with <b>Taunt</b>.
			// --------------------------------------------------------
			// GameTag:
			// - REBORN = 1
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("ULD_215", new CardDef(new Power
			{
				// TODO [ULD_215] Wrapped Golem && Test: Wrapped Golem_ULD_215
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
