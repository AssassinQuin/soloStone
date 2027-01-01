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
		private static void Define_DAL_256(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DAL_256] The Forest's Aid - COST:8
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Twinspell</b>
			//       Summon five 2/2 Treants.
			// --------------------------------------------------------
			// GameTag:
			// - TWINSPELL_COPY = 52821
			// - TWINSPELL = 1
			// --------------------------------------------------------
			cards.Add("DAL_256", new CardDef(new[] { "DAL_256ts" }, new Dictionary<PlayReq, int>() {{PlayReq.REQ_NUM_MINION_SLOTS,1}}, new Power
			{
				PowerTask = new SummonTask("DAL_256t2", 5)
			}) { Configure = card => {
                card.Text = "<b>Twinspell</b>\nSummon five 2/2 Treants.";
                card.RefTags.Clear();
            } });
		}
	}
}
