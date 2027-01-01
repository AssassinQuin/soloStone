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
		private static void Define_DRG_211(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DRG_211] Squallhunter - COST:4 [ATK:5/HP:7]
			// - Race: dragon, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Spell Damage +2</b>
			//       <b>Overload:</b> (2)
			// --------------------------------------------------------
			// GameTag:
			// - SPELLPOWER = 2
			// - OVERLOAD = 2
			// --------------------------------------------------------
			cards.Add("DRG_211", new CardDef(new Power
			{
				// TODO [DRG_211] Squallhunter && Test: Squallhunter_DRG_211
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
