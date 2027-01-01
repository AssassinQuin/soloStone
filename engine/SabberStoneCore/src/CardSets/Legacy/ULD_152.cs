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
		private static void Define_ULD_152(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [ULD_152] Pressure Plate - COST:2
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Secret:</b> After your opponent casts a spell, destroy a random enemy_minion.
			// --------------------------------------------------------
			// GameTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("ULD_152", new CardDef(new Power
			{
				// TODO [ULD_152] Pressure Plate && Test: Pressure Plate_ULD_152
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
