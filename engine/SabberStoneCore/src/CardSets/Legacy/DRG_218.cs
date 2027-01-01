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
		private static void Define_DRG_218(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [DRG_218] Corrupt Elementalist - COST:5 [ATK:3/HP:3]
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> <b>Invoke</b> Galakrond twice.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - 676 = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_218", new CardDef(new Power
			{
				// TODO [DRG_218] Corrupt Elementalist && Test: Corrupt Elementalist_DRG_218
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
