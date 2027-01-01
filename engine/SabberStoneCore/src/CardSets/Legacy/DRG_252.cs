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
		private static void Define_DRG_252(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [DRG_252] Phase Stalker - COST:2 [ATK:2/HP:3]
			// - Race: beast, Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]After you use your Hero
			//       Power, cast a <b>Secret</b>
			//       from your deck.
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("DRG_252", new CardDef(new Power
			{
				// TODO [DRG_252] Phase Stalker && Test: Phase Stalker_DRG_252
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
