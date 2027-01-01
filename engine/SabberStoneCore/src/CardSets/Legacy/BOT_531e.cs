#region copyright
// SabberStone, Hearthstone Simulator in C# .NET Core
// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
//
// SabberStone is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as
// published by the Free Software Foundation, either version 3 of the
// License.
// SabberStone is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
#endregion

#if NOSPAN
using SabberStoneCore.Model.Zones;
#else
using System;
#endif
using System.Collections.Generic;
using System.Linq;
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
	public partial class BoomsdayCardsGen
	{
		private static void Define_BOT_531e(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------- ENCHANTMENT - MAGE
			// [BOT_531e] Celestial Power (*) - COST:0
			// - Set: boomsday,
			// --------------------------------------------------------
			// Text: You have <b>Spell Damage +2</b> for your next spell this turn.
			// --------------------------------------------------------
			// GameTag:
			// - TAG_ONE_TURN_EFFECT = 1
			// --------------------------------------------------------
			cards.Add("BOT_531e", new CardDef(new Power
			{
				// Seems like there are some problems with Enchant SPELLPOWER effects not being removed
				Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2))
				{
					RemoveTrigger = (TriggerType.TURN_END, null),
				},
				Trigger = new Trigger(TriggerType.AFTER_CAST)
				{
					SingleTask = RemoveEnchantmentTask.Task
				}

				//Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)),
				//{
				//	IsOneTurnEffect = true
				//},
				//Trigger = new Trigger(TriggerType.AFTER_CAST)
				//{
				//	SingleTask = new RemoveEnchantmentTask()
				//}
			}));
		}
	}
}
