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
		private static void Define_LOOT_203t2(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [LOOT_203t2] Mithril Spellstone (*) - COST:7
			// - Set: lootapalooza, Rarity: rare
			// --------------------------------------------------------
			// Text: Summon two 5/5 Mithril Golems. <i>(Equip a weapon to upgrade.)</i>
			// --------------------------------------------------------
			cards.Add("LOOT_203t2", new CardDef(new Power
			{
				PowerTask = new SummonTask("LOOT_203t4", 2),
				Trigger = new Trigger(TriggerType.EQUIP_WEAPON)
				{
					TriggerActivation = TriggerActivation.HAND,
					TriggerSource = TriggerSource.FRIENDLY,
					FastExecution = true,
					SingleTask = new ChangeEntityTask("LOOT_203t3")
				}
			}));
		}
	}
}
