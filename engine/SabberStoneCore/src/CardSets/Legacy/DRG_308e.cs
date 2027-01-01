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
		private static void Define_DRG_308e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_308e] Shadowborn (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Summon {0}.
			// --------------------------------------------------------
			cards.Add("DRG_308e", new CardDef(new Power
			{
				// TODO [DRG_308e] Shadowborn && Test: Shadowborn_DRG_308e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_308e")
			}));
		}
	}
}
