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
		private static void Define_DRG_006(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [DRG_006] Corrosive Breath - COST:2
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: [x]Deal $3 damage to a
			//       minion. If you're holding
			//       a Dragon, it also hits
			//       the enemy hero. @spelldmg
			// --------------------------------------------------------
			cards.Add("DRG_006", new CardDef(new Power
			{
				// TODO [DRG_006] Corrosive Breath && Test: Corrosive Breath_DRG_006
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
