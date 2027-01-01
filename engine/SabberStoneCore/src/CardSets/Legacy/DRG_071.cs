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
		private static void Define_DRG_071(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_071] Bad Luck Albatross - COST:3 [ATK:4/HP:3]
			// - Race: beast, Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Shuffle two 1/1 Albatross into your opponent's deck.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DRG_071", new CardDef(new Power
			{
				// TODO [DRG_071] Bad Luck Albatross && Test: Bad Luck Albatross_DRG_071
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
