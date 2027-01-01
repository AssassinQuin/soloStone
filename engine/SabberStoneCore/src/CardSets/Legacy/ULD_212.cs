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
		private static void Define_ULD_212(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [ULD_212] Wild Bloodstinger - COST:6 [ATK:6/HP:9]
			// - Race: beast, Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Summon a minion from your opponent's hand. Attack it.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ULD_212", new CardDef(new Power
			{
				// TODO [ULD_212] Wild Bloodstinger && Test: Wild Bloodstinger_ULD_212
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
