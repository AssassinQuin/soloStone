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
		private static void Define_DRG_019(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [DRG_019] Scion of Ruin - COST:3 [ATK:3/HP:2]
			// - Race: dragon, Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Rush</b>. <b>Battlecry:</b> If you've <b>Invoked</b> twice, summon 2_copies of this.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - 676 = 1
			// - RUSH = 1
			// --------------------------------------------------------
			// RefTag:
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_019", new CardDef(new Power
			{
				// TODO [DRG_019] Scion of Ruin && Test: Scion of Ruin_DRG_019
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
