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
		private static void Define_LOOT_364(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [LOOT_364] Reckless Flurry - COST:3
			// - Set: lootapalooza, Rarity: epic
			// --------------------------------------------------------
			// Text: Spend all your Armor. Deal that much damage to all minions.
			// --------------------------------------------------------
			cards.Add("LOOT_364", new CardDef(new Power
			{
				// TODO Test: Reckless Flurry_LOOT_364
				PowerTask = ComplexTask.Create(
					new GetGameTagTask(GameTag.ARMOR, EntityType.HERO),
					new SetGameTagTask(GameTag.ARMOR, 0, EntityType.HERO),
					new DamageNumberTask(EntityType.OP_MINIONS))
			}));
		}
	}
}
