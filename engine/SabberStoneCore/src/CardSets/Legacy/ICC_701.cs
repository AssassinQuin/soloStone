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
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class IcecrownCardsGen
	{
		private static void Define_ICC_701(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ICC_701] Skulking Geist - COST:6 [ATK:4/HP:6]
			// - Set: icecrown, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Destroy all
			//       1-Cost spells in both hands and decks.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ICC_701", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.DECK),
					new FilterStackTask(SelfCondition.IsBaseTagValue(GameTag.COST, 1), SelfCondition.IsSpell),
					new MoveToGraveYard(EntityType.STACK),
					new IncludeTask(EntityType.HAND),
					new FilterStackTask(SelfCondition.IsBaseTagValue(GameTag.COST, 1), SelfCondition.IsSpell),
					new MoveToGraveYard(EntityType.STACK),
					new IncludeTask(EntityType.OP_DECK),
					new FilterStackTask(SelfCondition.IsBaseTagValue(GameTag.COST, 1), SelfCondition.IsSpell),
					new MoveToGraveYard(EntityType.STACK),
					new IncludeTask(EntityType.OP_HAND),
					new FilterStackTask(SelfCondition.IsBaseTagValue(GameTag.COST, 1), SelfCondition.IsSpell),
					new MoveToGraveYard(EntityType.STACK)),
			}));
		}
	}
}
