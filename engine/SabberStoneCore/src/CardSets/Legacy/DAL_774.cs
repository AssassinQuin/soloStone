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
		private static void Define_DAL_774(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_774] Exotic Mountseller - COST:7 [ATK:5/HP:8]
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: Whenever you cast a spell, summon a random
			//       3-Cost Beast.
			// --------------------------------------------------------
			cards.Add("DAL_774", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.CAST_SPELL)
					.SetTask(ComplexTask.SummonRandomMinion(GameTag.COST, 3))
					.SetSource(TriggerSource.FRIENDLY)
			}));
		}
	}
}
