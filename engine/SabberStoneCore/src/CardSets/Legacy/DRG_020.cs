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
		private static void Define_DRG_020(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [DRG_020] EVIL Quartermaster - COST:3 [ATK:2/HP:3]
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Add a <b>Lackey</b> to your hand. Gain 3 Armor.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - MARK_OF_EVIL = 1
			// --------------------------------------------------------
			cards.Add("DRG_020", new CardDef(new Power
			{
				// TODO [DRG_020] EVIL Quartermaster && Test: EVIL Quartermaster_DRG_020
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
