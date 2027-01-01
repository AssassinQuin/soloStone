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
using System.Collections.Generic;
using System.Linq;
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
	public partial class Expert1CardsGen
	{
		private static void Define_NEW1_036e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - WARRIOR
			// [NEW1_036e] Commanding Shout (*) - COST:0
			// - Set: expert1,
			// --------------------------------------------------------
			// Text: Can't be reduced below 1 Health this turn.
			// --------------------------------------------------------
			// GameTag:
			// - TAG_ONE_TURN_EFFECT = 1
			// --------------------------------------------------------
			cards.Add("NEW1_036e", new CardDef(new Power
			{
				Enchant = new Enchant(GameTag.HEALTH_MINIMUM, EffectOperator.SET, 1)
				{
					IsOneTurnEffect = true,
				},
				// Actual Commaning Shout does not use trigger.
				// Trigger implementation is introduced for performance;
				// otherwise Sabber have to check Character[GameTag.HEALTH_MINIMUM]
				// everytime when the character is damaged.
				Trigger = new Trigger(TriggerType.PREDAMAGE)
				{
					TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
					FastExecution = true,
					SingleTask = ComplexTask.Create(
						new IncludeTask(EntityType.TARGET),
						new FuncPlayablesTask(p =>
						{
							var m = (Minion)p[0];
							if (m.Game.CurrentEventData.EventNumber >= m.Health)
								m.Game.CurrentEventData.EventNumber = m.Health - 1;
							return p;
						}))
				}
			}));
		}
	}
}
