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
		private static void Define_DRG_321(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [DRG_321] Rolling Fireball - COST:5
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: Deal $8 damage to a minion. Any excess damage continues to
			//       the left or right. @spelldmg
			// --------------------------------------------------------
			// GameTag:
			// - ImmuneToSpellpower = 1
			// --------------------------------------------------------
			cards.Add("DRG_321", new CardDef(new Power
			{
				// TODO [DRG_321] Rolling Fireball && Test: Rolling Fireball_DRG_321
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
