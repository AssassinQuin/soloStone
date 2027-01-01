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
		private static void Define_LOOT_526(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [LOOT_526] The Darkness - COST:4 [ATK:20/HP:20]
			// - Set: lootapalooza, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]Starts dormant.
			//       <b>Battlecry:</b> Shuffle 3 Candles
			//       into the enemy deck. When
			//       drawn, this awakens.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("LOOT_526", new CardDef(new Power
			{
				// TODO [LOOT_526] The Darkness
				PowerTask = new EnqueueTask(3, new AddCardTo("LOOT_526t", EntityType.OP_DECK)),
				Trigger = new Trigger(TriggerType.ZONE)
				{
					SingleTask = new TransformTask("LOOT_526d", EntityType.SOURCE, true)
					//SingleTask = ComplexTask.Create(
					//	new TransformTask("LOOT_526d", EntityType.SOURCE),
					//	new AddEnchantmentTask("LOOT_526et", EntityType.CONTROLLER))
				}
			}));
		}
	}
}
