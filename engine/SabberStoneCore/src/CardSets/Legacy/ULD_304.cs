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
		private static void Define_ULD_304(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_304] King Phaoris - COST:10 [ATK:5/HP:5]
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> For each spell
			//       in your hand, summon a
			//       random minion of the
			//       same Cost.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ULD_304", new CardDef(new Power
			{
				// TODO [ULD_304] King Phaoris && Test: King Phaoris_ULD_304
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
