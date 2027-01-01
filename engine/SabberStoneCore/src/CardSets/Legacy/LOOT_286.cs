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
		private static void Define_LOOT_286(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - PALADIN
			// [LOOT_286] Unidentified Maul - COST:3 [ATK:2/HP:0]
			// - Set: lootapalooza, Rarity: rare
			// --------------------------------------------------------
			// Text: Gains a bonus effect in_your hand.
			// --------------------------------------------------------
			// Entourage: LOOT_286t2, LOOT_286t3, LOOT_286t1, LOOT_286t4
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// --------------------------------------------------------
			cards.Add("LOOT_286", new CardDef(new[] {"LOOT_286t2","LOOT_286t3","LOOT_286t1","LOOT_286t4"}, new Power
			{
				// TODO Test: Unidentified Maul_LOOT_286
				InfoCardId = "LOOT_286t3e",
				Trigger = TriggerLibrary.RevealUnidentifiedItem
			}));
		}
	}
}
