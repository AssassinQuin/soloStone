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
		private static void Define_DAL_550(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DAL_550] Underbelly Ooze - COST:7 [ATK:3/HP:5]
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: After this minion survives damage, summon a copy_of it.
			// --------------------------------------------------------
			cards.Add("DAL_550", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.TAKE_DAMAGE)
					.SetTask(new CopyTask(EntityType.SOURCE, Zone.PLAY))
					.SetSource(TriggerSource.SELF)
					.SetCondition(SelfCondition.IsNotDead)
			}));
		}
	}
}
