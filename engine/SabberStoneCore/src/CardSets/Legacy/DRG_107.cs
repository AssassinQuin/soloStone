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
		private static void Define_DRG_107(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DRG_107] Violet Spellwing - COST:1 [ATK:1/HP:1]
			// - Race: elemental, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Add an 'Arcane Missiles' spell to_your hand.
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DRG_107", new CardDef(new Power
			{
				// TODO [DRG_107] Violet Spellwing && Test: Violet Spellwing_DRG_107
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
