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
		private static void Define_ULD_184(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_184] Kobold Sandtrooper - COST:2 [ATK:2/HP:1]
			// - Fac: alliance, Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Deal 3 damage to the enemy_hero.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("ULD_184", new CardDef(new Power
			{
				// TODO [ULD_184] Kobold Sandtrooper && Test: Kobold Sandtrooper_ULD_184
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
