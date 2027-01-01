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
		private static void Define_DRG_204(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARLOCK
			// [DRG_204] Dark Skies - COST:3
			// - Fac: neutral, Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]Deal $1 damage to a
			//       random minion. Repeat
			//       for each card in your hand. @spelldmg
			// --------------------------------------------------------
			cards.Add("DRG_204", new CardDef(new Power
			{
				// TODO [DRG_204] Dark Skies && Test: Dark Skies_DRG_204
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
