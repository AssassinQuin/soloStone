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
		private static void Define_ULD_708(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - WARRIOR
			// [ULD_708] Livewire Lance - COST:3 [ATK:2/HP:0]
			// - Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: After your Hero attacks, add a <b>Lackey</b> to your_hand.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - 1359 = 1
			// --------------------------------------------------------
			// RefTag:
			// - MARK_OF_EVIL = 1
			// --------------------------------------------------------
			cards.Add("ULD_708", new CardDef(new Power
			{
				// TODO [ULD_708] Livewire Lance && Test: Livewire Lance_ULD_708
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
