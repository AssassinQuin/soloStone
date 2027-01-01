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
		private static void Define_DRG_217(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [DRG_217] Dragon's Pack - COST:5
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: Summon two 2/3 Spirit Wolves with <b>Taunt</b>. If you've <b>Invoked</b> twice, give them +3/+3.
			// --------------------------------------------------------
			// GameTag:
			// - 676 = 1
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// - EMPOWER = 1
			// --------------------------------------------------------
			cards.Add("DRG_217", new CardDef(new Power
			{
				// TODO [DRG_217] Dragon's Pack && Test: Dragon's Pack_DRG_217
				InfoCardId = "DRG_217e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
