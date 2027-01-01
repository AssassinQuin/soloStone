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
		private static void Define_LOOT_507t(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [LOOT_507t] Diamond Spellstone (*) - COST:7
			// - Set: lootapalooza, Rarity: rare
			// --------------------------------------------------------
			// Text: Resurrect 3 different friendly minions. @
			// --------------------------------------------------------
			// GameTag:
			// - TAG_SCRIPT_DATA_NUM_2 = 4
			// --------------------------------------------------------
			cards.Add("LOOT_507t", new CardDef(new Power
			{
				PowerTask = SpecificTask.DiamondSpellstone(3),
				Trigger = new Trigger(TriggerType.CAST_SPELL)
				{
					TriggerSource = TriggerSource.FRIENDLY,
					TriggerActivation = TriggerActivation.HAND,
					SingleTask = ComplexTask.ProgressSpellStoneUpdate("LOOT_507t2")
				}
			}) { Configure = card => card.ConsumesHistory = true });
		}
	}
}
