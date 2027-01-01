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
		private static void Define_LOOT_104(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [LOOT_104] Shifting Scroll - COST:0
			// - Set: lootapalooza, Rarity: common
			// --------------------------------------------------------
			// Text: Each turn this is in your hand, transform it into a random Mage spell.
			// --------------------------------------------------------
			// GameTag:
			// - HIDE_STATS = 1
			// --------------------------------------------------------
			// PlayReq:
			// - 73 = 0
			// --------------------------------------------------------
			cards.Add("LOOT_104", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_CANNOT_PLAY_THIS,0}}, new Power
			{
				// TODO Test: Shifting Scroll_LOOT_104
				Trigger = new Trigger(TriggerType.TURN_START)
				{
					TriggerActivation = TriggerActivation.HAND,
					SingleTask = ComplexTask.Create(
						new ChangeEntityTask(EntityType.SOURCE, CardType.SPELL, CardClass.MAGE, removeEnchantments: true),
						new AddEnchantmentTask("LOOT_104e", EntityType.SOURCE))
				}
			}));
		}
	}
}
