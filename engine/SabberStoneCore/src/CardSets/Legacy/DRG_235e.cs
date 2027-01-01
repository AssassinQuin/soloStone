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
		private static void Define_DRG_235e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_235e] Rider Talritha (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: +3/+3 and <b>Deathrattle:</b> Give a Dragon in your hand this enchant.
			// --------------------------------------------------------
			cards.Add("DRG_235e", new CardDef(new Power
			{
				// TODO [DRG_235e] Rider Talritha && Test: Rider Talritha_DRG_235e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_235e")
			}));
		}
	}
}
