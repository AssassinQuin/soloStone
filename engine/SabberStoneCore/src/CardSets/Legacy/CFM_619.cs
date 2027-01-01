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
		private static void Define_CFM_619(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [CFM_619] Kabal Chemist - COST:4 [ATK:3/HP:3]
			// - Set: gangs, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Add a random Potion to your hand.
			// --------------------------------------------------------
			// Entourage: CFM_065, CFM_021, CFM_603, CFM_604, CFM_611, CFM_620, CFM_094, CFM_661, CFM_662, CFM_608
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - MULTIPLE_CLASSES = 296
			// - MULTI_CLASS_GROUP = 3
			// - KABAL = 1
			// --------------------------------------------------------
			cards.Add("CFM_619", new CardDef(new[] {"CFM_065","CFM_021","CFM_603","CFM_604","CFM_611","CFM_620","CFM_094","CFM_661","CFM_662","CFM_608"}, new Power
			{
				PowerTask = ComplexTask.Create(
					new RandomEntourageTask(),
					new AddStackTo(EntityType.HAND))
			}));
		}
	}
}
