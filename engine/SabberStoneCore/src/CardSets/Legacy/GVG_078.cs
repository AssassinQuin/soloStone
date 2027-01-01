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
using SabberStoneCore.Actions;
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
	public partial class GvgCardsGen
	{
		private static void Define_GVG_078(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [GVG_078] Mechanical Yeti - COST:4 [ATK:4/HP:5]
			// - Race: mechanical, Set: gvg, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Give each player a <b>Spare Part.</b>
			// --------------------------------------------------------
			// Entourage: PART_007, PART_006, PART_005, PART_001, PART_003, PART_002, PART_004
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			// RefTag:
			// - SPARE_PART = 1
			// --------------------------------------------------------
			cards.Add("GVG_078", new CardDef(new[] {"PART_007","PART_006","PART_005","PART_001","PART_003","PART_002","PART_004"}, new Power
			{
				DeathrattleTask = ComplexTask.Create(
					ComplexTask.GetRandomEntourageCardToHand(),
					new RandomEntourageTask(1, true),
					new AddStackTo(EntityType.OP_HAND))
			}));
		}
	}
}
