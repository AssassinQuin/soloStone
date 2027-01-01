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
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class LootapaloozaCardsGen
	{
		private static void Define_LOOT_209(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- WEAPON - PRIEST
			// [LOOT_209] Dragon Soul - COST:3
			// - Set: lootapalooza, Rarity: legendary
			// --------------------------------------------------------
			// Text: After you cast 3 spells in a turn, summon a 5/5 Dragon.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DURABILITY = 3
			// --------------------------------------------------------
			cards.Add("LOOT_209", new CardDef(new Power
			{
				Trigger = new MultiTrigger(
					// AFTER_CAST: the 5/5 Dragon appears after the third spell resolves, so it cannot be
					// buffed by that spell's own effect (#362).
					new Trigger(TriggerType.AFTER_CAST)
					{
						TriggerSource = TriggerSource.FRIENDLY,
						SingleTask = ComplexTask.Create(
							new GetGameTagTask(GameTag.TAG_SCRIPT_DATA_NUM_1, EntityType.SOURCE),
							new MathAddTask(1),
							new SetGameTagNumberTask(GameTag.TAG_SCRIPT_DATA_NUM_1, EntityType.SOURCE),
							new SetGameTagNumberTask(GameTag.CUSTOM_KEYWORD_EFFECT, EntityType.SOURCE),
							new NumberConditionTask(3, RelaSign.EQ),
							new FlagTask(true, ComplexTask.Create(
								new SetGameTagTask(GameTag.TAG_SCRIPT_DATA_NUM_1, 0, EntityType.SOURCE),
								new SetGameTagTask(GameTag.CUSTOM_KEYWORD_EFFECT, 0, EntityType.SOURCE),
								new SummonTask("LOOT_209t"))))
					},
					new Trigger(TriggerType.TURN_END)
					{
						SingleTask = ComplexTask.Create(
							new SetGameTagTask(GameTag.TAG_SCRIPT_DATA_NUM_1, 0, EntityType.SOURCE),
							new SetGameTagTask(GameTag.CUSTOM_KEYWORD_EFFECT, 0, EntityType.SOURCE))
					})
			}));
		}
	}
}
