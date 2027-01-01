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
		private static void Define_ULD_178(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_178] Siamat - COST:7 [ATK:6/HP:6]
			// - Race: elemental, Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Gain 2 of <b>Rush</b>,
			//       <b>Taunt</b>, <b>Divine Shield</b>, or
			//       <b>Windfury</b> <i>(your choice).</i>
			// --------------------------------------------------------
			// Entourage: ULD_178a2, ULD_178a, ULD_178a3, ULD_178a4
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - WINDFURY = 1
			// - TAUNT = 1
			// - DIVINE_SHIELD = 1
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("ULD_178", new CardDef(new[] {"ULD_178a2","ULD_178a","ULD_178a3","ULD_178a4"}, new Power
			{
				// TODO [ULD_178] Siamat && Test: Siamat_ULD_178
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
