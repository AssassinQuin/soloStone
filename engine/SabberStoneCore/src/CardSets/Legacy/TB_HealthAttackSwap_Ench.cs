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
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class GangsCardsGen
	{
		private static void Define_TB_HealthAttackSwap_Ench(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [TB_HealthAttackSwap_Ench] Putricide's Potion (*) - COST:0
			// - Set: gangs,
			// --------------------------------------------------------
			// Text: Attack and Health have been swapped by Putricide
			// --------------------------------------------------------
			cards.Add("TB_HealthAttackSwap_Ench", new CardDef(new Power
			{
				// TODO [TB_HealthAttackSwap_Ench] Putricide's Potion && Test: Putricide's Potion_TB_HealthAttackSwap_Ench
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
