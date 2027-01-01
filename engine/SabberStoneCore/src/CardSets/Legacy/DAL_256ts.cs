using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DalaranCardsGen
	{
		private static void Define_DAL_256ts(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DAL_256ts] The Forest's Aid (*) - COST:8
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: Summon five 2/2 Treants.
			// --------------------------------------------------------
			cards.Add("DAL_256ts", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_NUM_MINION_SLOTS,1}}, new Power
			{
				PowerTask = new SummonTask("DAL_256t2", 5)
			}) { Configure = card => {
                card.Text = "Summon five 2/2 Treants.";
                card.RefTags.Clear();
                card.Tags[(GameTag)1635] = 4;
            } });
		}
	}
}
