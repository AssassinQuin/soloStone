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
		private static void Define_DAL_379t(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- WEAPON - HUNTER
			// [DAL_379t] Thori'dal, the Stars' Fury (*) - COST:3 [ATK:2/HP:0]
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: After your hero attacks, gain <b>Spell Damage +2</b> this turn.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DURABILITY = 3
			// --------------------------------------------------------
			// RefTag:
			// - SPELLPOWER = 1
			// --------------------------------------------------------
			cards.Add("DAL_379t", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.AFTER_ATTACK)
					.SetTask(new AddEnchantmentTask("DAL_379e", EntityType.HERO))
					.SetSource(TriggerSource.HERO)
			}));
		}
	}
}
