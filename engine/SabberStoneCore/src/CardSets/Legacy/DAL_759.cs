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
		private static void Define_DAL_759(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [DAL_759] Vicious Scraphound - COST:2 [ATK:2/HP:2]
			// - Race: mechanical, Set: dalaran, Rarity: common
			// --------------------------------------------------------
			// Text: Whenever this minion
			//       deals damage, gain that much Armor.
			// --------------------------------------------------------
			cards.Add("DAL_759", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.DEAL_DAMAGE)
					.SetTask(ComplexTask.Create(
						new GetEventNumberTask(),
						new ArmorTask()))
					.SetSource(TriggerSource.SELF)
			}));
		}
	}
}
