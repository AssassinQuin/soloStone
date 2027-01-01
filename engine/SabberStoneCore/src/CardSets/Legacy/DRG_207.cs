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
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_207(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DRG_207] Abyssal Summoner - COST:6 [ATK:2/HP:2]
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Summon a
			//       Demon with <b>Taunt</b> and stats
			//       equal to your hand size.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// --------------------------------------------------------
			cards.Add("DRG_207", new CardDef(new Power
			{
				// TODO [DRG_207] Abyssal Summoner && Test: Abyssal Summoner_DRG_207
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
