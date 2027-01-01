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
		private static void Define_ULD_273(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [ULD_273] Overflow - COST:7
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: Restore #5 Health
			//       to all characters.
			//       Draw 5 cards.
			// --------------------------------------------------------
			cards.Add("ULD_273", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(new HealTask(5, EntityType.ALL), new DrawTask(5))
			}) { Configure = card => {
                card.Text = "Restore #5 Health\nto all characters.\nDraw 5 cards.";
                card.RefTags.Clear();
            } });
		}
	}
}
