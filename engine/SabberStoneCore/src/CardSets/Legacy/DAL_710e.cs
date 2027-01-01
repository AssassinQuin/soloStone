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
		private static void Define_DAL_710e(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------- ENCHANTMENT - SHAMAN
			// [DAL_710e] Soul of the Murloc (*) - COST:0
			// - Fac: neutral, Set: dalaran,
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Summon a 1/1 Murloc.
			// --------------------------------------------------------
			cards.Add("DAL_710e", new CardDef(new Power
			{
				DeathrattleTask = new SummonTask("EX1_506a", side: SummonSide.DEATHRATTLE)
			}));
		}
	}
}
