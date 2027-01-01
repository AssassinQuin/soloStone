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
		private static void Define_DAL_570(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - PALADIN
			// [DAL_570] Never Surrender! - COST:1
			// - Set: dalaran, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Secret:</b> When your opponent casts a spell, give your minions +2_Health.
			// --------------------------------------------------------
			// GameTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("DAL_570", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.CAST_SPELL)
					.SetSecretTasks(new AddEnchantmentTask("DAL_570e", EntityType.MINIONS))
			}));
		}
	}
}
