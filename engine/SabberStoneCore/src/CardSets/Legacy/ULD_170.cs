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
		private static void Define_ULD_170(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - SHAMAN
			// [ULD_170] Weaponized Wasp - COST:3 [ATK:3/HP:3]
			// - Race: beast, Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> If you control
			//       a <b>Lackey</b>, deal 3_damage.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// PlayReq:
			// - REQ88 = 0
			// --------------------------------------------------------
			// RefTag:
			// - MARK_OF_EVIL = 1
			// --------------------------------------------------------
			cards.Add("ULD_170", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ88,0}}, new Power
			{
				// TODO [ULD_170] Weaponized Wasp && Test: Weaponized Wasp_ULD_170
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
