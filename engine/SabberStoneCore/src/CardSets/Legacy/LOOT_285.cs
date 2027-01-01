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
		private static void Define_LOOT_285(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [LOOT_285] Unidentified Shield - COST:6
			// - Set: lootapalooza, Rarity: common
			// --------------------------------------------------------
			// Text: Gain 5 Armor.
			//       Gains a bonus effect in_your hand.
			// --------------------------------------------------------
			// Entourage: LOOT_285t, LOOT_285t2, LOOT_285t3, LOOT_285t4
			// --------------------------------------------------------
			cards.Add("LOOT_285", new CardDef(new[] {"LOOT_285t","LOOT_285t2","LOOT_285t3","LOOT_285t4"}, new Power
			{
				// TODO Test: Unidentified Shield_LOOT_285
				PowerTask = new ArmorTask(5),
				Trigger = TriggerLibrary.RevealUnidentifiedItem
			}));
		}
	}
}
