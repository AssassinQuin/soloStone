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
		private static void Define_DAL_256t2(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [DAL_256t2] Treant (*) - COST:2 [ATK:2/HP:2]
			// - Set: dalaran,
			// --------------------------------------------------------
			cards.Add("DAL_256t2", new CardDef() { Configure = card => {
                card.Text = "";
                card.RefTags.Clear();
                card.SetPrintedCost(1);
                card.Tags[(GameTag)2831] = 1;
            } });
		}
	}
}
